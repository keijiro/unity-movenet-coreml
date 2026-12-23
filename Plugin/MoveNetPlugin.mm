#import <CoreML/CoreML.h>
#import <CoreVideo/CoreVideo.h>
#import <Metal/Metal.h>
#import "IUnityGraphics.h"
#import "IUnityGraphicsMetal.h"

#include <TargetConditionals.h>
#include <atomic>
#include <chrono>

namespace
{
constexpr int JointCount = 17;
enum State { Loading, Idle, InFlight, Complete, Failed };
enum Model { Lightning, Thunder };
enum ComputeUnits { All = 0, CpuOnly = 1, CpuAndGpu = 2, CpuAndNeuralEngine = 3 };
IUnityGraphicsMetalV2 *metal;

MLModelConfiguration *ConfigurationForComputeUnits(int computeUnits)
{
    MLModelConfiguration *config = [MLModelConfiguration new];
    switch (computeUnits)
    {
        case All: config.computeUnits = MLComputeUnitsAll; break;
        case CpuOnly: config.computeUnits = MLComputeUnitsCPUOnly; break;
        case CpuAndGpu: config.computeUnits = MLComputeUnitsCPUAndGPU; break;
        case CpuAndNeuralEngine: config.computeUnits = MLComputeUnitsCPUAndNeuralEngine; break;
        default: return nil;
    }
    return config;
}
}

// The managed owner, queued render event and GPU completion each hold their own
// reference. Disabling the component never has to drain Unity's render thread.
@interface MNInference : NSObject
{
@public
    std::atomic<State> state;
    NSString *failure;
    id<MTLTexture> staging;
    float points[JointCount * 3];
    double milliseconds;
}
- (void)loadWithDevice:(id<MTLDevice>)device resource:(NSString *)resource computeUnits:(int)computeUnits;
- (void)encodeCopy;
@end

@implementation MNInference
{
    MLModel *_model;
    id<MLFeatureProvider> _input;
    CVPixelBufferRef _pixels;
    CVMetalTextureCacheRef _cache;
    CVMetalTextureRef _view;
    dispatch_queue_t _queue;
}

- (instancetype)init
{
    if ((self = [super init]))
    {
        state = Loading;
        _queue = dispatch_queue_create("jp.keijiro.movenet-coreml", DISPATCH_QUEUE_SERIAL);
    }
    return self;
}

- (void)dealloc
{
    if (_view) CFRelease(_view);
    if (_cache) CFRelease(_cache);
    if (_pixels) CFRelease(_pixels);
}

- (void)fail:(NSString *)reason
{
    failure = reason ?: @"Unknown Core ML error.";
    state = Failed;
}

- (void)loadWithDevice:(id<MTLDevice>)device resource:(NSString *)resource computeUnits:(int)computeUnits
{
    dispatch_async(_queue, ^{
        @autoreleasepool
        {
            if (!device) return [self fail:@"The Unity Metal device is unavailable."];
            if (!resource) return [self fail:@"Unsupported MoveNet model."];
            MLModelConfiguration *config = ConfigurationForComputeUnits(computeUnits);
            if (!config) return [self fail:@"Unsupported MoveNet compute units."];
#if TARGET_OS_IPHONE
            // iOS has no plugin bundle to carry resources. The package's build
            // processor copies the models into StreamingAssets, which Unity
            // places under Data/Raw in the app bundle.
            NSURL *url = [NSBundle.mainBundle URLForResource:resource
                withExtension:@"mlmodelc" subdirectory:@"Data/Raw/MoveNet"];
#else
            // In the Editor the main bundle belongs to Unity. Resolve models
            // relative to the plugin that defines this class in both hosts.
            NSURL *url = [[NSBundle bundleForClass:MNInference.class]
                URLForResource:resource withExtension:@"mlmodelc"];
#endif
            if (!url) return [self fail:[NSString stringWithFormat:@"The compiled %@ model is unavailable.", resource]];

            NSError *error = nil;
            self->_model = [MLModel modelWithContentsOfURL:url configuration:config error:&error];
            if (!self->_model) return [self fail:error.localizedDescription];

            MLImageConstraint *imageConstraint = self->_model.modelDescription
                .inputDescriptionsByName[@"image"].imageConstraint;
            auto width = self->staging.width;
            auto height = self->staging.height;
            if (!imageConstraint || imageConstraint.pixelsWide != width || imageConstraint.pixelsHigh != height)
                return [self fail:@"The MoveNet input texture size does not match the model."];

            // Core ML holds the pixel buffer and the Metal encoder writes its
            // texture view. Both must refer to the same IOSurface for the
            // feature provider to see each new frame without a CPU copy.
            NSDictionary *attributes = @{
                (id)kCVPixelBufferIOSurfacePropertiesKey: @{},
                (id)kCVPixelBufferMetalCompatibilityKey: @YES
            };
            if (CVPixelBufferCreate(nil, width, height, kCVPixelFormatType_32BGRA,
                (__bridge CFDictionaryRef)attributes, &self->_pixels) != kCVReturnSuccess ||
                CVMetalTextureCacheCreate(nil, nil, device, nil, &self->_cache) != kCVReturnSuccess ||
                CVMetalTextureCacheCreateTextureFromImage(nil, self->_cache, self->_pixels,
                    nil, MTLPixelFormatBGRA8Unorm, width, height, 0, &self->_view) != kCVReturnSuccess)
                return [self fail:@"Could not create the Metal-backed Core ML input surface."];

            MLFeatureValue *image = [MLFeatureValue featureValueWithPixelBuffer:self->_pixels];
            self->_input = [[MLDictionaryFeatureProvider alloc]
                initWithDictionary:@{@"image": image} error:&error];
            if (!self->_input) return [self fail:error.localizedDescription];
            self->state = Idle;
        }
    });
}

- (void)predict
{
    NSError *error = nil;
    auto start = std::chrono::steady_clock::now();
    id<MLFeatureProvider> output = [_model predictionFromFeatures:_input error:&error];
    milliseconds = std::chrono::duration<double, std::milli>(
        std::chrono::steady_clock::now() - start).count();
    if (!output) return [self fail:error.localizedDescription];

    MLMultiArray *array = [output featureValueForName:@"keypoints"].multiArrayValue;
    if (array.dataType != MLMultiArrayDataTypeFloat32 || ![array.shape isEqual:@[@1, @1, @17, @3]])
        return [self fail:@"Unexpected MoveNet keypoint tensor type or shape."];
    [array getBytesWithHandler:^(const void *bytes, NSInteger length) {
        const float *values = static_cast<const float *>(bytes);
        // The tensor shape fixes the joint and channel counts, but Core ML
        // supplies the strides for this mapping. Pack the triples for MNRead.
        auto strides = array.strides;
        auto jointStride = strides[2].integerValue;
        auto channelStride = strides[3].integerValue;
        for (int j = 0; j < JointCount; j++)
            for (int c = 0; c < 3; c++)
                self->points[j * 3 + c] = values[j * jointStride + c * channelStride];
    }];
    state = Complete;
}

- (void)encodeCopy
{
    // Unity owns this command buffer and will commit it. Close its active
    // encoder before opening a blit encoder on the same ordered GPU timeline.
    metal->EndCurrentCommandEncoder();
    id<MTLCommandBuffer> buffer = metal->CurrentCommandBuffer();
    id<MTLBlitCommandEncoder> encoder = [buffer blitCommandEncoder];
    if (!encoder) return [self fail:@"Could not encode the MoveNet input copy."];
    [encoder copyFromTexture:staging sourceSlice:0 sourceLevel:0
                sourceOrigin:MTLOriginMake(0, 0, 0) sourceSize:MTLSizeMake(staging.width, staging.height, 1)
                   toTexture:CVMetalTextureGetTexture(_view) destinationSlice:0
            destinationLevel:0 destinationOrigin:MTLOriginMake(0, 0, 0)];
    [encoder endEncoding];
    // Encoding alone leaves the pixel buffer in use by the GPU. Completion
    // makes it safe to read and the serial queue keeps prediction off the
    // driver's completion thread.
    [buffer addCompletedHandler:^(id<MTLCommandBuffer> completed) {
        if (completed.status == MTLCommandBufferStatusError)
            return [self fail:completed.error.localizedDescription];
        dispatch_async(self->_queue, ^{ @autoreleasepool { [self predict]; } });
    }];
}
@end

#define MN_EXPORT extern "C" __attribute__((visibility("default")))

static void UNITY_INTERFACE_API LoadPlugin(IUnityInterfaces *interfaces)
{
    metal = interfaces->Get<IUnityGraphicsMetalV2>();
}

#if TARGET_OS_IPHONE
// Every static plugin shares UnityFramework's symbol table, so an exported
// UnityPluginLoad would collide with any other plugin that defines one.
// Register a private entry point instead. Unity calls it during registration
// once its graphics device exists, which is before any detector can start.
extern "C" void UnityRegisterPlugin(void (*load)(IUnityInterfaces *), void (*unload)());
#else
MN_EXPORT void UnityPluginLoad(IUnityInterfaces *interfaces) { LoadPlugin(interfaces); }
#endif

MN_EXPORT void *MNCreateWithOptions(void *texture, int model, int computeUnits)
{
#if TARGET_OS_IPHONE
    if (!metal) UnityRegisterPlugin(LoadPlugin, nullptr);
#endif
    NSString *resource = nil;
    switch (model)
    {
        case Lightning: resource = @"MoveNet"; break;
        case Thunder: resource = @"MoveNetThunder"; break;
    }
    MNInference *session = [MNInference new];
    session->staging = (__bridge id<MTLTexture>)texture;
    [session loadWithDevice:metal ? metal->MetalDevice() : nil resource:resource computeUnits:computeUnits];
    return (__bridge_retained void *)session;
}

MN_EXPORT void MNRelease(void *handle)
{
    CFRelease(handle);
}

static void UNITY_INTERFACE_API RenderEvent(int, void *ticket)
{
    @autoreleasepool
    {
        MNInference *session = (__bridge_transfer MNInference *)ticket;
        [session encodeCopy];
    }
}

MN_EXPORT UnityRenderingEventAndData MNGetRenderEvent() { return RenderEvent; }

MN_EXPORT void *MNBegin(void *handle)
{
    MNInference *session = (__bridge MNInference *)handle;
    State expected = Idle;
    if (!session->state.compare_exchange_strong(expected, InFlight)) return nullptr;
    // The event can run after MNRelease. RenderEvent consumes this retain
    // even if the component has already moved on to another session.
    return (__bridge_retained void *)session;
}

// An acquire load pairs with the worker publishing its result through state.
MN_EXPORT int MNState(void *handle)
{
    return ((__bridge MNInference *)handle)->state.load();
}

MN_EXPORT const char *MNError(void *handle)
{
    return ((__bridge MNInference *)handle)->failure.UTF8String;
}

MN_EXPORT void MNRead(void *handle, float *points, double *milliseconds)
{
    MNInference *session = (__bridge MNInference *)handle;
    memcpy(points, session->points, sizeof(session->points));
    *milliseconds = session->milliseconds;
    // Complete keeps the result stable through both copies. Returning to Idle
    // here lets the next submission reuse the input surface and result storage.
    session->state = Idle;
}
