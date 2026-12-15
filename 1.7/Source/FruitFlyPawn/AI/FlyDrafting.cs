using HarmonyLib;
using RimWorld;
using Verse;

namespace FruitFlyPawn
{
    [HarmonyPatch(typeof(Pawn_DraftController))]
    internal static class FlyDrafting
    {
        [HarmonyPostfix]
        [HarmonyPatch(nameof(Pawn_DraftController.ShowDraftGizmo), MethodType.Getter)]
        private static void HideDraftCommand(Pawn ___pawn, ref bool __result)
        {
            if (___pawn.def == FlyDefOf.FruitFly_Connectome)
                __result = false;
        }

        // Group orders and other callers can skip the command. Stop drafting
        // before RimWorld clears queued jobs or interrupts the current one.
        [HarmonyPrefix]
        [HarmonyPatch(nameof(Pawn_DraftController.Drafted), MethodType.Setter)]
        private static bool AllowDraftChange(Pawn ___pawn, bool __0) =>
            !__0 || ___pawn.def != FlyDefOf.FruitFly_Connectome;

        // RimWorld reads the saved flag directly, bypassing the setter.
        [HarmonyPostfix]
        [HarmonyPatch(nameof(Pawn_DraftController.ExposeData))]
        private static void ClearLoadedDraft(Pawn ___pawn, ref bool ___draftedInt)
        {
            if (Scribe.mode == LoadSaveMode.LoadingVars && ___pawn.def == FlyDefOf.FruitFly_Connectome)
                ___draftedInt = false;
        }
    }
}
