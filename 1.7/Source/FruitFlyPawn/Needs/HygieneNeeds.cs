using System;
using System.Runtime.CompilerServices;
using DubsBadHygiene;
using FruitFlyPawn.Neural;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace FruitFlyPawn
{
    internal static class HygieneNeeds
    {
        public static float Drive(Pawn_NeedsTracker needs, FlyAction action)
        {
            if (!FruitFlyPawnMod.BadHygieneActive || needs == null)
                return 0f;

            Need need = GetEnabledNeed(needs, action);
            return 1f - Math.Clamp(need?.CurLevelPercentage ?? 1f, 0f, 1f);
        }

        // Both Dubs job givers call GetPriority inside TryGiveJob. Only the
        // instances in our own tree should defer that decision to the brain.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void PatchJobPriorities(Harmony harmony)
        {
            var prefix = new HarmonyMethod(typeof(HygieneNeeds), nameof(UseNeuralPriority));
            harmony.Patch(AccessTools.Method(typeof(JobGiver_DrinkWater), nameof(ThinkNode.GetPriority)), prefix);
            harmony.Patch(AccessTools.Method(typeof(JobGiver_UseToilet), nameof(ThinkNode.GetPriority)), prefix);
        }

        private static bool UseNeuralPriority(ThinkNode __instance, Pawn __0, ref float __result)
        {
            if (__instance.parent is not ThinkNode_FlyNeed gate)
                return true;

            __result = gate.GetPriority(__0);
            return false;
        }

        // Only compile this method when Dubs is active. Its types must stay
        // out of signatures and fields so the mod can load without its DLL.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Need GetEnabledNeed(Pawn_NeedsTracker needs, FlyAction action)
        {
            return action switch
            {
                FlyAction.Drink when DubsBadHygiene.Settings.ThirstNeed => needs.TryGetNeed<Need_Thirst>(),
                FlyAction.UseToilet when DubsBadHygieneMod.Settings?.BladderNeed == true => needs.TryGetNeed<Need_Bladder>(),
                _ => null
            };
        }
    }
}
