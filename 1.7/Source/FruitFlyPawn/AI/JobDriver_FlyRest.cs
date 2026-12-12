using System.Collections.Generic;
using Verse;
using Verse.AI;

namespace FruitFlyPawn
{
    /// <summary>
    /// Rest/grooming behavior. When motor neuron activity is low,
    /// the fly enters an idle state, mimicking Drosophila's natural
    /// grooming and resting behaviors.
    /// </summary>
    public class JobDriver_FlyRest : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return true;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            Toil restToil = ToilMaker.MakeToil("FlyRest");
            restToil.defaultCompleteMode = ToilCompleteMode.Delay;
            restToil.defaultDuration = Rand.Range(120, 300);
            restToil.tickAction = delegate
            {
                // Occasional random rotation (grooming/looking around)
                if (pawn.IsHashIntervalTick(90))
                {
                    pawn.Rotation = Rot4.Random;
                }
            };
            yield return restToil;
        }
    }
}
