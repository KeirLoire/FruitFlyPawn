using FruitFlyPawn.Neural;
using RimWorld;
using Verse;
using Verse.AI;

namespace FruitFlyPawn
{
    /// <summary>Offer the native job only when its neural action wins.</summary>
    public class ThinkNode_FlyNeed : ThinkNode_Conditional
    {
        public FlyAction action;

        protected override bool Satisfied(Pawn pawn)
        {
            if (pawn.TryGetComp<CompFlyBrain>()?.Decoder?.CurrentAction != action)
                return false;

            if (action == FlyAction.Sleep)
                return SleepNeed.CanStart(pawn);

            return pawn.IsFreeColonist && HygieneNeeds.Drive(pawn.needs, action) > 0f
                && !FoodUtility.ShouldBeFedBySomeone(pawn);
        }

        public override float GetPriority(Pawn pawn) => Satisfied(pawn) ? 1f : 0f;

        public override ThinkNode DeepCopy(bool resolve = true)
        {
            var copy = (ThinkNode_FlyNeed)base.DeepCopy(resolve);
            copy.action = action;
            return copy;
        }
    }
}
