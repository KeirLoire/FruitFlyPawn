using System;
using System.Runtime.CompilerServices;
using DubsBadHygiene;
using FruitFlyPawn.Neural;
using RimWorld;

namespace FruitFlyPawn
{
    internal static class HygieneNeeds
    {
        public static float Drive(Pawn_NeedsTracker needs, FlyAction action)
        {
            if (!FruitFlyPawnMod.BadHygieneActive || needs == null)
                return 0f;

            // Both bars fall as urgency rises. Start near the normal Dubs
            // job threshold and reach full stimulation at zero.
            Need need = GetEnabledNeed(needs, action);
            float level = Math.Clamp(need?.CurLevelPercentage ?? 1f, 0f, 1f);
            return level <= 0.3f ? 1f - 2f * level : 0f;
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
