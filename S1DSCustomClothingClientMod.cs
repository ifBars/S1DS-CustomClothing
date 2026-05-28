#if CLIENT
using System.Collections;
using DedicatedServerMod.API;
using DedicatedServerMod.API.Client;
using DedicatedServerMod.API.Metadata;
using MelonLoader;

[assembly: MelonInfo(typeof(S1DSMod.CustomClothing.S1DSCustomClothingClientMod), S1DSMod.CustomClothing.AddonMetadata.ModName, S1DSMod.CustomClothing.AddonMetadata.Version, S1DSMod.CustomClothing.AddonMetadata.Author)]
[assembly: MelonGame("TVGS", "Schedule I")]
[assembly: S1DSClientModIdentity(S1DSMod.CustomClothing.AddonMetadata.ModId, S1DSMod.CustomClothing.AddonMetadata.Version)]

namespace S1DSMod.CustomClothing;

/// <summary>
/// Client-side addon that stages and registers custom clothing before the dedicated join completes.
/// </summary>
public sealed class S1DSCustomClothingClientMod : ClientMelonModBase
{
    private ClientCustomClothingManager? _customClothingManager;
    private ClientJoinPreparationRegistration? _joinPreparationRegistration;

    public override void OnInitializeMelon()
    {
        _customClothingManager = new ClientCustomClothingManager(LoggerInstance);
        LoggerInstance.Msg("S1DS custom clothing client addon initialized.");
    }

    public override void OnClientInitialize()
    {
        _customClothingManager?.Initialize();
        _joinPreparationRegistration?.Dispose();

        if (S1DS.Client.Connection == null)
        {
            LoggerInstance.Warning("Custom clothing join preparation could not register because the client connection service is unavailable.");
            return;
        }

        _joinPreparationRegistration = S1DS.Client.Connection.RegisterJoinPreparation(
            AddonMetadata.ModId,
            builder => builder
                .WithPriority(100)
                .WithPrepare(PrepareForJoin)
                .WithFinalize(FinalizePreparedJoin)
                .WithReset(ResetPreparedJoin));
    }

    public override void OnSceneWasLoaded(int buildIndex, string sceneName)
    {
        _customClothingManager?.OnSceneLoaded(sceneName);
    }

    public override void OnClientShutdown()
    {
        _joinPreparationRegistration?.Dispose();
        _joinPreparationRegistration = null;
        _customClothingManager?.OnDisconnected();
    }

    public override void OnDisconnectedFromServer()
    {
        _customClothingManager?.OnDisconnected();
    }

    private IEnumerator PrepareForJoin(ClientJoinPreparationContext context)
    {
        return _customClothingManager?.PrepareForConnection(context.Host, context.Port) ?? EmptyRoutine();
    }

    private void FinalizePreparedJoin(ClientJoinPreparationContext context)
    {
        if (_customClothingManager == null || _customClothingManager.RegisterPreparedContent())
        {
            return;
        }

        context.Fail(_customClothingManager.LastSyncError);
    }

    private void ResetPreparedJoin(ClientJoinPreparationContext context)
    {
        _customClothingManager?.OnDisconnected();
    }

    private static IEnumerator EmptyRoutine()
    {
        yield break;
    }
}
#endif
