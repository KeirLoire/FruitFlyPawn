using System.Collections.Generic;
using Verse;
using Verse.AI;

namespace FruitFlyPawn
{
    /// <summary>
    /// Wait in place without turning or initiating combat. Grooming has a job
    /// expiry, while an idle pawn waits until the brain selects a valid job.
    /// </summary>
    public class JobDriver_FlyRest : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return true;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            var restToil = ToilMaker.MakeToil("FlyRest");
            restToil.initAction = () => pawn.pather.StopDead();
            restToil.defaultCompleteMode = ToilCompleteMode.Never;
            yield return restToil;
        }
    }
}
