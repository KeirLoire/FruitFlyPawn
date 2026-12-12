using System.Collections.Generic;
using Verse;
using Verse.AI;

namespace FruitFlyPawn
{
    /// <summary>
    /// Sprint away from a threat or toward thermal relief after a neural emergency decision.
    /// </summary>
    public class JobDriver_FlyFlee : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return true;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            Toil fleeToil = Toils_Goto.GotoCell(TargetIndex.A, PathEndMode.OnCell);
            fleeToil.defaultCompleteMode = ToilCompleteMode.PatherArrival;
            yield return fleeToil;
        }
    }
}
