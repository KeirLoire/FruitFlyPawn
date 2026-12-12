using HarmonyLib;
using RimWorld;
using Verse;

namespace FruitFlyPawn
{
    // Apply the same rule at creation, recruitment and need recalculation.
    // Humanlike colonists still require Mood for vanilla thought handling.
    [HarmonyPatch(typeof(Pawn_NeedsTracker), "ShouldHaveNeed")]
    internal static class FlyNeedFilter
    {
        private static void Postfix(Pawn ___pawn, NeedDef __0, ref bool __result)
        {
            if (__result && __0.needClass == typeof(Need_Joy) && ___pawn.def == FlyDefOf.FruitFly_Connectome)
                __result = false;
        }
    }
}
