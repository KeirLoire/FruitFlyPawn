using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Verse;
using Verse.AI;

namespace FruitFlyPawn
{
    // RimWorld checks Mood < threshold for both risk alerts and the three
    // timers. Zero lets even an empty Mood bar clear those timers normally.
    [HarmonyPatch]
    internal static class FlyMoodBreakThresholds
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.PropertyGetter(typeof(MentalBreaker), nameof(MentalBreaker.BreakThresholdMinor));
            yield return AccessTools.PropertyGetter(typeof(MentalBreaker), nameof(MentalBreaker.BreakThresholdMajor));
            yield return AccessTools.PropertyGetter(typeof(MentalBreaker), nameof(MentalBreaker.BreakThresholdExtreme));
        }

        private static bool Prefix(Pawn ___pawn, ref float __result)
        {
            if (___pawn?.def != FlyDefOf.FruitFly_Connectome)
                return true;

            __result = 0f;
            return false;
        }
    }

    // A direct mood-break request can bypass the timers. Leave TryDoMentalBreak
    // available to events that select a particular break independently of Mood.
    [HarmonyPatch(typeof(MentalBreaker), nameof(MentalBreaker.TryDoRandomMoodCausedMentalBreak))]
    internal static class FlyMoodBreaks
    {
        private static bool Prefix(Pawn ___pawn) => ___pawn?.def != FlyDefOf.FruitFly_Connectome;
    }
}
