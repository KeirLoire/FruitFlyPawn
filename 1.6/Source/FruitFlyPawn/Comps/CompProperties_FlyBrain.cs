using Verse;

namespace FruitFlyPawn
{
    public class CompProperties_FlyBrain : CompProperties
    {
        public int neuronCount = Neural.NeuralConstants.DEFAULT_NEURON_COUNT;
        public int ticksPerDecision = Neural.NeuralConstants.DEFAULT_TICKS_PER_DECISION;
        public int lifStepsPerTick = Neural.NeuralConstants.DEFAULT_STEPS_PER_TICK;

        public CompProperties_FlyBrain()
        {
            compClass = typeof(CompFlyBrain);
        }
    }
}
