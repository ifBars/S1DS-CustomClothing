#if SERVER
using DedicatedServerMod.API;
using DedicatedServerMod.API.Metadata;
using DedicatedServerMod.API.Server;
using MelonLoader;
using Newtonsoft.Json;

[assembly: MelonInfo(typeof(S1DSMod.CustomClothing.S1DSCustomClothingServerMod), S1DSMod.CustomClothing.AddonMetadata.ModName, S1DSMod.CustomClothing.AddonMetadata.Version, S1DSMod.CustomClothing.AddonMetadata.Author)]
[assembly: MelonGame("TVGS", "Schedule I")]
[assembly: S1DSClientCompanion(S1DSMod.CustomClothing.AddonMetadata.ModId, S1DSMod.CustomClothing.AddonMetadata.DisplayName, Required = true, MinVersion = S1DSMod.CustomClothing.AddonMetadata.Version)]

namespace S1DSMod.CustomClothing;

/// <summary>
/// Server-side addon that discovers, registers, and serves custom clothing content.
/// </summary>
public sealed class S1DSCustomClothingServerMod : ServerMelonModBase
{
    private ServerCustomClothingManager? _customClothingManager;
    private ServerStatusQueryRegistration? _statusQueryRegistration;
    private bool _mainSceneInitialized;

    public override void OnInitializeMelon()
    {
        _customClothingManager = new ServerCustomClothingManager(LoggerInstance);
        LoggerInstance.Msg("S1DS custom clothing server addon initialized.");
    }

    public override void OnServerInitialize()
    {
        _statusQueryRegistration?.Dispose();

        if (S1DS.Server.StatusQuery == null)
        {
            LoggerInstance.Warning("Custom clothing status-query registration could not be created because the server status-query service is unavailable.");
            return;
        }

        _statusQueryRegistration = S1DS.Server.StatusQuery.RegisterHandler(
            AddonMetadata.ModId,
            builder => builder
                .WithPriority(100)
                .WithHandler(HandleStatusQuery));
    }

    public override void OnSceneWasLoaded(int buildIndex, string sceneName)
    {
        if (!string.Equals(sceneName, "Main", StringComparison.Ordinal) || _mainSceneInitialized || _customClothingManager == null)
        {
            return;
        }

        _customClothingManager.Initialize();
        _mainSceneInitialized = true;
    }

    public override void OnSceneWasUnloaded(int buildIndex, string sceneName)
    {
        if (string.Equals(sceneName, "Main", StringComparison.Ordinal))
        {
            _mainSceneInitialized = false;
        }
    }

    public override void OnServerShutdown()
    {
        _statusQueryRegistration?.Dispose();
        _statusQueryRegistration = null;
        _mainSceneInitialized = false;
    }

    public override void OnUpdate()
    {
        if (_mainSceneInitialized)
        {
            _customClothingManager?.Tick();
        }
    }

    private void HandleStatusQuery(ServerStatusQueryContext context)
    {
        if (string.Equals(context.RequestLine, AddonMetadata.ManifestCommand, StringComparison.Ordinal))
        {
            CustomClothingManifest manifest = _customClothingManager?.GetManifest() ?? new CustomClothingManifest();
            context.Respond(JsonConvert.SerializeObject(new CustomClothingManifestResponse
            {
                Success = true,
                Manifest = manifest
            }));
            return;
        }

        if (!context.RequestLine.StartsWith(AddonMetadata.AssetCommand, StringComparison.Ordinal))
        {
            return;
        }

        string itemId = context.RequestLine.Length > AddonMetadata.AssetCommand.Length
            ? context.RequestLine.Substring(AddonMetadata.AssetCommand.Length).Trim()
            : string.Empty;

        if (string.IsNullOrWhiteSpace(itemId))
        {
            context.Respond(JsonConvert.SerializeObject(new CustomClothingAssetResponse
            {
                Success = false,
                Error = "Missing custom clothing item id."
            }));
            return;
        }

        if (_customClothingManager == null || !_customClothingManager.TryGetAssetPayload(itemId, out CustomClothingAssetPayload? payload) || payload == null)
        {
            context.Respond(JsonConvert.SerializeObject(new CustomClothingAssetResponse
            {
                Success = false,
                Error = $"Custom clothing '{itemId}' was not found."
            }));
            return;
        }

        context.Respond(JsonConvert.SerializeObject(new CustomClothingAssetResponse
        {
            Success = true,
            Asset = payload
        }));
    }
}
#endif
