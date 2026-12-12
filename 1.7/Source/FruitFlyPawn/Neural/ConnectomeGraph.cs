using System;
using System.Collections.Generic;
using Verse;

namespace FruitFlyPawn.Neural
{
    /// <summary>
    /// Stores a connectome subcircuit in Compressed Sparse Row (CSR) format
    /// for cache-friendly, O(synapses) iteration.
    /// 
    /// The CSR format uses three arrays:
    /// - RowPointers[i] gives the index into ColumnIndices/SynapseWeights
    ///   where neuron i's outgoing synapses begin
    /// - ColumnIndices[j] gives the post-synaptic neuron index
    /// - SynapseWeights[j] holds a synthetic weight or the raw MaleCNS synapse count
    /// </summary>
    public partial class ConnectomeGraph
    {
        public int NeuronCount { get; private set; }
        public int SynapseCount { get; private set; }
        public int ConnectionCount => ColumnIndices.Length;
        public long[] BodyIds { get; private set; }
        public bool IsMaleCns => BodyIds != null;
        internal float[] InputGain { get; private set; }

        // CSR arrays
        public int[] RowPointers { get; private set; }      // Length: NeuronCount + 1
        public int[] ColumnIndices { get; private set; }     // Length: ConnectionCount
        public float[] SynapseWeights { get; private set; }  // Length: ConnectionCount

        // Neuron metadata
        public NeuronType[] Types { get; private set; }             // Length: NeuronCount
        public Neurotransmitter[] NeurotransmitterTypes { get; private set; } // Length: NeuronCount

        // Sensory/Motor neuron index mappings
        public Dictionary<SensoryChannel, List<int>> SensoryNeurons { get; private set; }
        public Dictionary<MotorChannel, List<int>> MotorNeurons { get; private set; }

        public ConnectomeGraph()
        {
            SensoryNeurons = new Dictionary<SensoryChannel, List<int>>();
            MotorNeurons = new Dictionary<MotorChannel, List<int>>();
        }

        /// <summary>
        /// Deterministic standalone network used when the optional dataset is unavailable.
        /// </summary>
        public static ConnectomeGraph GenerateSyntheticSubcircuit(int neuronCount = NeuralConstants.DEFAULT_NEURON_COUNT)
        {
            var graph = new ConnectomeGraph();
            graph.NeuronCount = neuronCount;

            var rand = new System.Random(42); // Deterministic seed for reproducibility

            // Allocate neuron metadata
            graph.Types = new NeuronType[neuronCount];
            graph.NeurotransmitterTypes = new Neurotransmitter[neuronCount];

            // Partition neurons into layers (matching Drosophila proportions)
            // ~15% sensory, ~70% interneurons, ~15% motor
            int sensoryCount = (int)(neuronCount * 0.15f);
            int motorCount = (int)(neuronCount * 0.15f);
            int interCount = neuronCount - sensoryCount - motorCount;

            for (int i = 0; i < neuronCount; i++)
            {
                if (i < sensoryCount)
                {
                    graph.Types[i] = NeuronType.Sensory;
                    graph.NeurotransmitterTypes[i] = Neurotransmitter.Acetylcholine; // Sensory neurons are cholinergic
                }
                else if (i < sensoryCount + interCount)
                {
                    graph.Types[i] = NeuronType.Interneuron;
                    // ~40% GABAergic (inhibitory), ~60% cholinergic (excitatory) — matches Drosophila ratios
                    graph.NeurotransmitterTypes[i] = rand.NextDouble() < 0.4 
                        ? Neurotransmitter.GABA 
                        : Neurotransmitter.Acetylcholine;
                }
                else
                {
                    graph.Types[i] = NeuronType.Motor;
                    graph.NeurotransmitterTypes[i] = Neurotransmitter.Acetylcholine;
                }
            }

            // Keep the original seven groups broad. The additional senses
            // and actions each use one cell within the same neuron budget.
            int motorStart = sensoryCount + interCount;
            MapSyntheticLayer(graph.SensoryNeurons, 0, sensoryCount, (int)SensoryChannel.Thirst);
            MapSyntheticLayer(graph.MotorNeurons, motorStart, motorCount, (int)MotorChannel.Drink);

            // Build adjacency lists, then convert to CSR
            // Create a small-world connectivity pattern:
            // - Dense feedforward connections: sensory → inter → motor
            // - Sparse recurrent connections within interneuron layer
            // - Lateral inhibition between competing motor groups
            var adjacencyLists = new List<(int target, float weight)>[neuronCount];
            for (int i = 0; i < neuronCount; i++)
            {
                adjacencyLists[i] = new List<(int, float)>();
            }

            // Feedforward: sensory → interneurons (sparse, ~5% connectivity)
            for (int s = 0; s < sensoryCount; s++)
            {
                for (int inter = sensoryCount; inter < sensoryCount + interCount; inter++)
                {
                    if (rand.NextDouble() < 0.05)
                    {
                        float weight = (float)(rand.NextDouble() * 2.0 + 0.5); // 0.5 to 2.5
                        adjacencyLists[s].Add((inter, weight));
                    }
                }
            }

            // Recurrent: interneuron ↔ interneuron (very sparse, ~1% connectivity)
            for (int i = sensoryCount; i < sensoryCount + interCount; i++)
            {
                for (int j = sensoryCount; j < sensoryCount + interCount; j++)
                {
                    if (i != j && rand.NextDouble() < 0.01)
                    {
                        float weight;
                        if (graph.NeurotransmitterTypes[i] == Neurotransmitter.GABA)
                            weight = -(float)(rand.NextDouble() * 2.0 + 0.5);
                        else
                            weight = (float)(rand.NextDouble() * 1.5 + 0.3);
                        adjacencyLists[i].Add((j, weight));
                    }
                }
            }

            // Feedforward: interneurons → motor (sparse, ~3% connectivity)
            for (int inter = sensoryCount; inter < sensoryCount + interCount; inter++)
            {
                for (int m = motorStart; m < neuronCount; m++)
                {
                    if (rand.NextDouble() < 0.03)
                    {
                        float weight;
                        if (graph.NeurotransmitterTypes[inter] == Neurotransmitter.GABA)
                            weight = -(float)(rand.NextDouble() * 3.0 + 1.0);
                        else
                            weight = (float)(rand.NextDouble() * 2.0 + 0.5);
                        adjacencyLists[inter].Add((m, weight));
                    }
                }
            }

            // Giant Fiber shortcut: strong direct sensory → GF motor connection
            if (graph.SensoryNeurons.ContainsKey(SensoryChannel.VisualLooming) &&
                graph.MotorNeurons.ContainsKey(MotorChannel.GiantFiber))
            {
                foreach (int sensory in graph.SensoryNeurons[SensoryChannel.VisualLooming])
                {
                    foreach (int motor in graph.MotorNeurons[MotorChannel.GiantFiber])
                    {
                        adjacencyLists[sensory].Add((motor, 5.0f)); // Very strong direct connection
                    }
                }
            }

            // Direct sensory pathways for the standalone network only.
            void LinkResponse(SensoryChannel input, MotorChannel output)
            {
                foreach (int sensory in graph.SensoryNeurons[input])
                    foreach (int motor in graph.MotorNeurons[output])
                        adjacencyLists[sensory].Add((motor, 16f));
            }
            LinkResponse(SensoryChannel.Thirst, MotorChannel.Drink);
            LinkResponse(SensoryChannel.Bladder, MotorChannel.UseToilet);
            LinkResponse(SensoryChannel.LightContrast, MotorChannel.SeekLight);
            LinkResponse(SensoryChannel.SleepPressure, MotorChannel.Sleep);
            LinkResponse(SensoryChannel.Heat, MotorChannel.SeekCooler);
            LinkResponse(SensoryChannel.Cold, MotorChannel.SeekWarmer);
            LinkResponse(SensoryChannel.Hunger, MotorChannel.Forage);
            LinkResponse(SensoryChannel.Comfort, MotorChannel.SeekComfort);
            LinkResponse(SensoryChannel.Beauty, MotorChannel.SeekBeauty);
            LinkResponse(SensoryChannel.Indoors, MotorChannel.SeekIndoors);
            LinkResponse(SensoryChannel.Outdoors, MotorChannel.SeekOutdoors);

            // Convert adjacency lists to CSR
            int totalSynapses = 0;
            for (int i = 0; i < neuronCount; i++)
                totalSynapses += adjacencyLists[i].Count;

            graph.SynapseCount = totalSynapses;
            graph.RowPointers = new int[neuronCount + 1];
            graph.ColumnIndices = new int[totalSynapses];
            graph.SynapseWeights = new float[totalSynapses];

            int idx = 0;
            for (int i = 0; i < neuronCount; i++)
            {
                graph.RowPointers[i] = idx;
                foreach (var (target, weight) in adjacencyLists[i])
                {
                    graph.ColumnIndices[idx] = target;
                    graph.SynapseWeights[idx] = weight;
                    idx++;
                }
            }
            graph.RowPointers[neuronCount] = idx;

            Log.Message($"[FruitFlyPawn] Synthetic connectome generated: {neuronCount} neurons, {totalSynapses} synapses");
            return graph;
        }

        private static void MapSyntheticLayer<T>(Dictionary<T, List<int>> groups, int start, int count, int regularGroups)
            where T : struct, Enum
        {
            var channels = Enum.GetValues<T>();
            int available = Math.Max(regularGroups, count - (channels.Length - regularGroups));
            int width = available / regularGroups;
            int extra = available % regularGroups;
            int next = start;
            for (int i = 0; i < channels.Length; i++)
            {
                int size = i < regularGroups ? width : 1;
                if (i < extra)
                    size++;
                var cells = new List<int>(size);
                for (int j = 0; j < size && next < start + count; j++)
                    cells.Add(next++);
                groups[channels[i]] = cells;
            }
        }
    }
}
