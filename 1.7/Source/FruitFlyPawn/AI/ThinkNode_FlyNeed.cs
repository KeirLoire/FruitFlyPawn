using FruitFlyPawn.Neural;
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

            return pawn.IsFreeColonist && HygieneNeeds.Drive(pawn.needs, action) > 0f;
        }

        public override float GetPriority(Pawn pawn)
        {
            if (!Satisfied(pawn))
                return 0f;

            // Sleep eligibility was checked above. Reapplying the default
            // free-time threshold here would veto a neural decision at dusk.
            return action == FlyAction.Sleep ? 8f : subNodes[0].GetPriority(pawn);
        }

        public override ThinkNode DeepCopy(bool resolve = true)
        {
            var copy = (ThinkNode_FlyNeed)base.DeepCopy(resolve);
            copy.action = action;
            return copy;
        }
    }
}
