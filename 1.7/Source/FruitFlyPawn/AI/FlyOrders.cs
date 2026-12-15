using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace FruitFlyPawn
{
    [HarmonyPatch]
    internal static class FlyOrders
    {
        internal const string Refusal = "Fruit fly pawns don't take orders.";

        private static bool IsFly(Pawn pawn) => pawn.def == FlyDefOf.FruitFly_Connectome;

        // RimWorld filters the acting pawns through CanTakeOrder. Other
        // colonists can still interact with a fly or receive a group order.
        [HarmonyPostfix]
        [HarmonyPatch(typeof(Pawn), nameof(Pawn.CanTakeOrder), MethodType.Getter)]
        private static void ExcludeFromOrders(Pawn __instance, ref bool __result)
        {
            if (IsFly(__instance))
                __result = false;
        }

        // The built-in filter silently skips pawns. Explain once per click,
        // before the menu removes them from the selection.
        [HarmonyPrefix]
        [HarmonyPatch(typeof(FloatMenuMakerMap), nameof(FloatMenuMakerMap.GetOptions))]
        private static void ExplainRefusal(List<Pawn> selectedPawns)
        {
            var fly = selectedPawns.Find(p => IsFly(p) && p.IsFreeColonist);
            if (fly != null)
                Messages.Message(Refusal, fly, MessageTypeDefOf.RejectInput, historical: false);
        }

        // Direct and prioritized orders can bypass the menu. Reject them
        // before they reserve a target, clear the queue or interrupt a job.
        [HarmonyPrefix]
        [HarmonyPatch(typeof(Pawn_JobTracker), nameof(Pawn_JobTracker.TryTakeOrderedJob))]
        private static bool RejectOrder(Pawn ___pawn, ref bool __result)
        {
            if (!IsFly(___pawn))
                return true;

            if (___pawn.IsFreeColonist)
                Messages.Message(Refusal, ___pawn, MessageTypeDefOf.RejectInput, historical: false);
            __result = false;
            return false;
        }
    }
}
