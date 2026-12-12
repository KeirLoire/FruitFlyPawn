using FruitFlyPawn.Neural;
using RimWorld;
using Verse;
using Verse.AI;

namespace FruitFlyPawn
{
    /// <summary>
    /// Emergency escape behavior driven by the Giant Fiber system.
    /// This is checked at the top of the ThinkTree priority list
    /// and triggers an immediate flee response when the Giant Fiber
    /// neurons fire above the emergency threshold.
    /// 
    /// In real Drosophila, the Giant Fiber is a pair of large neurons
    /// that mediate extremely fast escape responses (< 10ms latency),
    /// bypassing normal decision circuits.
    /// </summary>
    public class ThinkNode_FlyEmergency : ThinkNode_JobGiver
    {
        protected override Job TryGiveJob(Pawn pawn)
        {
            CompFlyBrain brain = pawn.TryGetComp<CompFlyBrain>();
            if (brain == null || !brain.IsInitialized || brain.Decoder == null)
                return null;

            // Only trigger on Giant Fiber emergency threshold
            if (!brain.Decoder.ChannelActivations.TryGetValue(MotorChannel.GiantFiber, out float gfActivation))
                return null;

            if (gfActivation < NeuralConstants.EMERGENCY_THRESHOLD)
                return null;

            // Emergency flee!
            Thing threat = brain.Decoder.ThreatSource;
            if (threat != null && !threat.Destroyed)
            {
                Job fleeJob = FleeUtility.FleeJob(pawn, threat, 20);
                if (fleeJob != null)
                {
                    return fleeJob;
                }
            }

            return null;
        }
    }
}
