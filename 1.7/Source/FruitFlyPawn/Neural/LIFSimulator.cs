using System;

namespace FruitFlyPawn.Neural
{
    /// <summary>
    /// Leaky Integrate-and-Fire (LIF) spiking neural network simulator.
    /// 
    /// Each neuron maintains a membrane potential that:
    /// 1. Decays toward resting potential with time constant TAU
    /// 2. Receives input current from synaptic connections
    /// 3. Fires a spike when threshold is reached
    /// 4. Resets to V_RESET after spiking and enters a refractory period
    /// 
    /// This is the standard computational neuroscience model used in
    /// connectome simulations (DesktopFly, Doomfly, etc.)
    /// </summary>
    public class LIFSimulator
    {
        // Neuron state arrays
        private float[] membranePotentials;
        private float[] inputCurrents;
        private float[] synapticCurrents;
        private bool[] spiked;
        private float[] refractoryTimers;

        // Spike rate tracking (exponential moving average)
        private float[] spikeRates;
        private const float SPIKE_RATE_DECAY = 0.95f;
        private const float SPIKE_RATE_INCREMENT = 0.2f;

        // Configuration
        private readonly int neuronCount;
        private readonly float tau;
        private readonly float vRest;
        private readonly float vThreshold;
        private readonly float vReset;
        private readonly float dt;
        private readonly float refractoryPeriod;

        public int NeuronCount => neuronCount;
        public bool[] Spiked => spiked;
        public float[] SpikeRates => spikeRates;
        public float[] MembranePotentials => membranePotentials;
        public float[] InputCurrents => inputCurrents;

        public LIFSimulator(int neuronCount,
            float tau = NeuralConstants.TAU,
            float vRest = NeuralConstants.V_REST,
            float vThreshold = NeuralConstants.V_THRESHOLD,
            float vReset = NeuralConstants.V_RESET,
            float dt = NeuralConstants.DT,
            float refractoryPeriod = NeuralConstants.REFRACTORY_PERIOD)
        {
            this.neuronCount = neuronCount;
            this.tau = tau;
            this.vRest = vRest;
            this.vThreshold = vThreshold;
            this.vReset = vReset;
            this.dt = dt;
            this.refractoryPeriod = refractoryPeriod;

            membranePotentials = new float[neuronCount];
            inputCurrents = new float[neuronCount];
            spiked = new bool[neuronCount];
            refractoryTimers = new float[neuronCount];
            spikeRates = new float[neuronCount];

            // Initialize all membrane potentials to resting potential
            for (int i = 0; i < neuronCount; i++)
            {
                membranePotentials[i] = vRest;
            }
        }

        /// <summary>
        /// Inject external current into a specific neuron.
        /// Used by SensoryEncoder to feed game state into the network.
        /// </summary>
        public void InjectCurrent(int neuronIndex, float current)
        {
            if (neuronIndex >= 0 && neuronIndex < neuronCount)
            {
                inputCurrents[neuronIndex] += current;
            }
        }

        /// <summary>
        /// Clear external inputs without losing pending MaleCNS spikes.
        /// </summary>
        public void ClearInputs()
        {
            Array.Clear(inputCurrents, 0, neuronCount);
        }

        /// <summary>
        /// Execute one timestep of the LIF simulation.
        /// 
        /// Algorithm:
        /// 1. Propagate spikes through synaptic connections (CSR traversal)
        /// 2. Update membrane potentials via leaky integration
        /// 3. Check threshold crossings and generate spikes
        /// 4. Reset spiked neurons and update refractory timers
        /// 5. Update exponential moving average spike rates
        /// </summary>
        public void Step(ConnectomeGraph graph)
        {
            // Deliver each recorded spike exactly once, independent of body ID
            // order, including spikes from the end of the previous decision.
            var gain = graph.InputGain;
            if (gain != null)
                PropagateMaleCnsSpikes(graph);
            Array.Clear(spiked, 0, neuronCount);

            // Phase 2: Leaky integration of membrane potential
            for (int i = 0; i < neuronCount; i++)
            {
                spikeRates[i] *= SPIKE_RATE_DECAY;

                // Skip neurons in refractory period
                if (refractoryTimers[i] > 0)
                {
                    refractoryTimers[i] -= dt;
                    continue;
                }

                // dV/dt = -(V - V_rest)/tau + I/C
                // Using forward Euler integration:
                // V(t+dt) = V(t) + dt * (-(V(t) - V_rest)/tau + I(t))
                float current = inputCurrents[i];
                if (gain != null)
                    current += synapticCurrents[i] * gain[i];
                float dv = dt * (-(membranePotentials[i] - vRest) / tau + current);
                membranePotentials[i] += dv;

                // Phase 3: Threshold check
                if (membranePotentials[i] >= vThreshold)
                {
                    spiked[i] = true;
                    spikeRates[i] += SPIKE_RATE_INCREMENT;
                    membranePotentials[i] = vReset;
                    refractoryTimers[i] = refractoryPeriod;

                    // Standalone mode retains its original immediate propagation.
                    if (gain != null)
                        continue;

                    int rowStart = graph.RowPointers[i];
                    int rowEnd = graph.RowPointers[i + 1];
                    for (int j = rowStart; j < rowEnd; j++)
                    {
                        int postNeuron = graph.ColumnIndices[j];
                        float weight = graph.SynapseWeights[j];

                        // Apply neurotransmitter-dependent weight scaling
                        float scaledWeight;
                        switch (graph.NeurotransmitterTypes[i])
                        {
                            case Neurotransmitter.GABA:
                                scaledWeight = weight * NeuralConstants.INHIBITORY_WEIGHT_SCALE;
                                break;
                            default:
                                scaledWeight = weight * NeuralConstants.EXCITATORY_WEIGHT_SCALE;
                                break;
                        }

                        inputCurrents[postNeuron] += scaledWeight;
                    }
                }
            }
        }

        private void PropagateMaleCnsSpikes(ConnectomeGraph graph)
        {
            synapticCurrents ??= new float[neuronCount];
            Array.Clear(synapticCurrents);
            for (int pre = 0; pre < neuronCount; pre++)
            {
                if (!spiked[pre])
                    continue;

                // The table contains unsigned counts. The sign is a model
                // assumption based on the presynaptic transmitter prediction.
                float sign = graph.NeurotransmitterTypes[pre] is Neurotransmitter.GABA
                    or Neurotransmitter.Histamine or Neurotransmitter.Glutamate ? -1f : 1f;
                for (int j = graph.RowPointers[pre]; j < graph.RowPointers[pre + 1]; j++)
                    synapticCurrents[graph.ColumnIndices[j]] += sign * graph.SynapseWeights[j];
            }
        }

        /// <summary>
        /// Run multiple simulation steps. Used to advance the network
        /// by several milliseconds per game tick.
        /// </summary>
        public void RunSteps(ConnectomeGraph graph, int steps)
        {
            for (int s = 0; s < steps; s++)
            {
                Step(graph);
            }
        }

        /// <summary>
        /// Get the average spike rate for a group of neurons.
        /// Used by MotorDecoder to read motor neuron activity.
        /// </summary>
        public float GetGroupSpikeRate(System.Collections.Generic.List<int> neuronIndices)
        {
            if (neuronIndices == null || neuronIndices.Count == 0)
                return 0f;

            float sum = 0f;
            for (int i = 0; i < neuronIndices.Count; i++)
            {
                sum += spikeRates[neuronIndices[i]];
            }
            return sum / neuronIndices.Count;
        }

        /// <summary>
        /// Reset the entire simulation state.
        /// </summary>
        public void Reset()
        {
            for (int i = 0; i < neuronCount; i++)
            {
                membranePotentials[i] = vRest;
            }
            Array.Clear(inputCurrents, 0, neuronCount);
            Array.Clear(spiked, 0, neuronCount);
            Array.Clear(refractoryTimers, 0, neuronCount);
            Array.Clear(spikeRates, 0, neuronCount);
            if (synapticCurrents != null)
                Array.Clear(synapticCurrents);
        }
    }
}
