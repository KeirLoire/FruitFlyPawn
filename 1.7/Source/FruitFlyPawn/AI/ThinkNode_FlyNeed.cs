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
            return pawn.IsFreeColonist
                && pawn.TryGetComp<CompFlyBrain>()?.Decoder?.CurrentAction == action
                && HygieneNeeds.Drive(pawn.needs, action) > 0f;
        }

        public override float GetPriority(Pawn pawn)
        {
            // Keep the provider's own checks for an active need and a usable job.
            return Satisfied(pawn) ? subNodes[0].GetPriority(pawn) : 0f;
        }

        public override ThinkNode DeepCopy(bool resolve = true)
        {
            var copy = (ThinkNode_FlyNeed)base.DeepCopy(resolve);
            copy.action = action;
            return copy;
        }
    }
}
