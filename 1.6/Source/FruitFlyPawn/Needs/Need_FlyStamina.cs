using RimWorld;
using Verse;

namespace FruitFlyPawn
{
    /// <summary>
    /// A custom Need representing the fruit fly's energy/stamina.
    /// Decays over time and is restored by eating.
    /// Low stamina biases the connectome toward rest behavior
    /// by reducing sensory sensitivity.
    /// 
    /// This need is auto-discovered by RimWorld's NeedDef system
    /// and attached to qualifying pawns.
    /// </summary>
    public class Need_FlyStamina : Need
    {
        private const float FALL_PER_DAY = 0.4f;
        private const float REST_RECOVERY_PER_TICK = 0.001f;
        private const float EAT_RECOVERY = 0.3f;

        public Need_FlyStamina(Pawn pawn) : base(pawn)
        {
            threshPercents = new System.Collections.Generic.List<float> { 0.2f, 0.5f };
        }

        public override float MaxLevel => 1.0f;

        public override bool ShowOnNeedList => pawn?.TryGetComp<CompFlyBrain>() != null;

        public override int GUIChangeArrow
        {
            get
            {
                if (IsFrozen)
                    return 0;
                return CurLevel < 0.5f ? -1 : 0;
            }
        }

        /// <summary>
        /// Called every 150 ticks by Pawn_NeedsTracker.
        /// </summary>
        public override void NeedInterval()
        {
            if (IsFrozen || pawn?.TryGetComp<CompFlyBrain>() == null)
                return;

            // Decay stamina over time
            float fallAmount = FALL_PER_DAY / 60000f * 150f; // 150 ticks per interval
            CurLevel -= fallAmount;

            // If pawn is currently resting (not moving), recover some stamina
            if (pawn.CurJob?.def == FlyDefOf.FlyRest)
            {
                CurLevel += REST_RECOVERY_PER_TICK * 150f;
            }

            // Clamp
            if (CurLevel < 0f) CurLevel = 0f;
            if (CurLevel > MaxLevel) CurLevel = MaxLevel;
        }

        /// <summary>
        /// Call this when the fly eats to restore stamina.
        /// </summary>
        public void NotifyAte()
        {
            CurLevel += EAT_RECOVERY;
            if (CurLevel > MaxLevel) CurLevel = MaxLevel;
        }
    }
}
