using System.IO;
using UnityEditor;
using UnityEditor.Build;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace MoveNet.CoreML.Editor {

sealed class ModelBuildProcessor : BuildPlayerProcessor
{
    // The macOS bundle is the only copy of the compiled models in the package.
    // An iOS app has no plugin bundle, so it receives them as StreamingAssets,
    // where the native loader looks for them under Data/Raw/MoveNet.
    const string Resources = "Runtime/Plugins/macOS/MoveNetPlugin.bundle/Contents/Resources";
    static readonly string[] Models = { "MoveNet.mlmodelc", "MoveNetThunder.mlmodelc" };

    public override void PrepareForBuild(BuildPlayerContext context)
    {
        if (context.BuildPlayerOptions.target != BuildTarget.iOS) return;
        var package = PackageInfo.FindForAssembly(typeof(ModelBuildProcessor).Assembly);
        foreach (var model in Models)
            context.AddAdditionalPathToStreamingAssets(
                Path.Combine(package.resolvedPath, Resources, model), $"MoveNet/{model}");
    }
}

} // namespace MoveNet.CoreML.Editor
