using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using Apache.Arrow;
using Apache.Arrow.Compression;
using Apache.Arrow.Ipc;

namespace FruitFlyPawn.Neural
{
    public partial class ConnectomeGraph
    {
        // Pin the three matching Janelia v1.0 tables. Reject partial/mixed releases
        // before letting Arrow decode a file or publishing a graph to the game.
        internal const string AnnotationsFile = "body-annotations-male-cns-v1.0-minconf-0.5.feather";
        internal const string TransmittersFile = "body-neurotransmitters-male-cns-v1.0.feather";
        internal const string WeightsFile = "connectome-weights-male-cns-v1.0-minconf-0.5.feather";

        private const int TracedCount = 165_122;
        private const int EdgeCount = 25_563_197;

        private static void VerifyFile(FileStream file, string sha256)
        {
            if (Convert.ToHexString(SHA256.HashData(file)) != sha256)
                throw new InvalidDataException($"Checksum mismatch for {file.Name}. Expected the original MaleCNS v1.0 file.");
            file.Position = 0;
        }

        private static IEnumerable<RecordBatch> ReadTable(FileStream file)
        {
            using var reader = new ArrowFileReader(file, new CompressionCodecFactory());
            while (reader.ReadNextRecordBatch() is RecordBatch batch)
            {
                using (batch)
                    yield return batch;
            }
        }

        internal static ConnectomeGraph LoadMaleCns(string directory)
        {
            var graph = new ConnectomeGraph();
            var indices = new Dictionary<long, int>();
            graph.ReadNeurons(directory, indices);
            graph.ReadTransmitters(directory, indices);
            graph.ReadConnections(directory, indices);
            return graph;
        }

        private void ReadNeurons(string directory, Dictionary<long, int> indices)
        {
            foreach (var channel in Enum.GetValues<SensoryChannel>())
                SensoryNeurons[channel] = new List<int>();
            foreach (var channel in Enum.GetValues<MotorChannel>())
                MotorNeurons[channel] = new List<int>();

            var bodies = new List<long>();
            var types = new List<NeuronType>();
            using var file = File.OpenRead(Path.Combine(directory, AnnotationsFile));
            VerifyFile(file, "2177E246113E4CFBF1E7772EC37C6DA1955FF22E8063D0B1F833101F99A9A3B2");
            foreach (var batch in ReadTable(file))
            {
                var ids = ((Int64Array)batch.Column("bodyId")).Values;
                var status = (StringArray)batch.Column("status");
                var type = (StringArray)batch.Column("type");
                var category = (StringArray)batch.Column("class");
                var subclass = (StringArray)batch.Column("subclass");
                var side = (StringArray)batch.Column("somaSide");

                for (int i = 0; i < batch.Length; i++)
                {
                    if (status.GetString(i) != "Traced")
                        continue;

                    int index = bodies.Count;
                    indices.Add(ids[i], index);
                    bodies.Add(ids[i]);
                    types.Add(MapChannels(index, type.GetString(i), category.GetString(i),
                        subclass.GetString(i), side.GetString(i)));
                }
            }

            NeuronCount = bodies.Count;
            BodyIds = bodies.ToArray();
            Types = types.ToArray();
            if (NeuronCount != TracedCount)
                throw new InvalidDataException($"Unexpected traced body count: {NeuronCount}.");

            foreach (var channel in SensoryNeurons)
                if (channel.Value.Count == 0)
                    throw new InvalidDataException($"Missing sensory group {channel.Key}.");
            foreach (var channel in MotorNeurons)
                if (channel.Value.Count == 0)
                    throw new InvalidDataException($"Missing output group {channel.Key}.");
        }

        // The dataset supplies cell annotations, not RimWorld actions. These are
        // stimulation and readout sites, not extra connections in the graph.
        private NeuronType MapChannels(int index, string type, string category, string subclass, string side)
        {
            SensoryChannel? input = type switch
            {
                "LC4" or "LPLC2" => SensoryChannel.VisualLooming,
                "R1-R6" => SensoryChannel.AmbientLight,
                "LC10a" => SensoryChannel.LightContrast,
                "ExR1" or "TuBu06" => SensoryChannel.SleepPressure,
                "T4a" or "T4b" or "T4c" or "T4d" or "T5a" or "T5b" or "T5c" or "T5d" => SensoryChannel.VisualMotion,
                "ORN_DM1" or "ORN_DM2" or "ORN_VA2" => SensoryChannel.OlfactoryFood,
                "ORN_DA2" or "ORN_DL5" => SensoryChannel.OlfactoryDanger,
                "HRN_VP4" => SensoryChannel.Thirst,
                "TRN_VP2" => SensoryChannel.Heat,
                "TRN_VP3a" or "TRN_VP3b" => SensoryChannel.Cold,
                "ISN" => SensoryChannel.Hunger,
                // Gameplay proxies for the four RimWorld location needs.
                "SNpp39" => SensoryChannel.Comfort,
                "LC9" => SensoryChannel.Beauty,
                "LC15" => SensoryChannel.Indoors,
                "LC10d" => SensoryChannel.Outdoors,
                _ when category == "mechanosensory_proprioceptive" && subclass == "abdomen" => SensoryChannel.Bladder,
                _ when category == "thermosensory" => SensoryChannel.Thermosensory,
                _ when subclass is "wind_gravity" or "grooming" => SensoryChannel.Mechanosensory,
                _ when category == "mechanosensory_tactile" => SensoryChannel.Nociceptor,
                _ => null
            };
            if (input.HasValue)
            {
                SensoryNeurons[input.Value].Add(index);
                return NeuronType.Sensory;
            }

            MotorChannel? output = type switch
            {
                "DNp20" => MotorChannel.ForwardWalk,
                "DNpe017" when side == "L" => MotorChannel.TurnLeft,
                "DNpe017" when side == "R" => MotorChannel.TurnRight,
                "DNp01" => MotorChannel.GiantFiber,
                "DM1_lPN" or "DM2_lPN" or "VA2_adPN" => MotorChannel.Forage,
                "aIPg1" or "aIPg2" => MotorChannel.Attack,
                "DNg07" => MotorChannel.Groom,
                "VP4_vPN" => MotorChannel.Drink,
                "IN09A032" => MotorChannel.UseToilet,
                "AOTU014" => MotorChannel.SeekLight,
                "ER5" => MotorChannel.Sleep,
                "VP2_l2PN" => MotorChannel.SeekCooler,
                "VP3+_l2PN" => MotorChannel.SeekWarmer,
                "IN14A086" => MotorChannel.SeekComfort,
                "PVLP004" => MotorChannel.SeekBeauty,
                "PVLP121" => MotorChannel.SeekIndoors,
                "AOTU007" => MotorChannel.SeekOutdoors,
                _ => null
            };
            if (!output.HasValue)
                return NeuronType.Interneuron;

            MotorNeurons[output.Value].Add(index);
            return NeuronType.Motor;
        }

        private void ReadTransmitters(string directory, Dictionary<long, int> indices)
        {
            NeurotransmitterTypes = new Neurotransmitter[NeuronCount];
            System.Array.Fill(NeurotransmitterTypes, Neurotransmitter.Unknown);
            using var file = File.OpenRead(Path.Combine(directory, TransmittersFile));
            VerifyFile(file, "95C9289220663ABEB3409F3AD9E5A7F8A53F8093F5139D15502CD08DA8879621");
            foreach (var batch in ReadTable(file))
            {
                var ids = ((Int64Array)batch.Column("body")).Values;
                var nt = (StringArray)batch.Column("consensus_nt");
                for (int i = 0; i < batch.Length; i++)
                {
                    if (!indices.TryGetValue(ids[i], out int index))
                        continue;
                    NeurotransmitterTypes[index] = nt.GetString(i) switch
                    {
                        "acetylcholine" => Neurotransmitter.Acetylcholine,
                        "gaba" => Neurotransmitter.GABA,
                        "glutamate" => Neurotransmitter.Glutamate,
                        "histamine" => Neurotransmitter.Histamine,
                        "dopamine" => Neurotransmitter.Dopamine,
                        "serotonin" => Neurotransmitter.Serotonin,
                        "octopamine" => Neurotransmitter.Octopamine,
                        _ => Neurotransmitter.Unknown
                    };
                }
            }
        }

        private void ReadConnections(string directory, Dictionary<long, int> indices)
        {
            using var file = new FileStream(Path.Combine(directory, WeightsFile), FileMode.Open,
                FileAccess.Read, FileShare.Read, 1024 * 1024, FileOptions.SequentialScan);
            VerifyFile(file, "E35DA783D1C686B2B58B3B87CD6A403AE43BFCFBA8BFF28E08EF752C1A56AFC1");
            RowPointers = new int[NeuronCount + 1];
            ColumnIndices = new int[EdgeCount];
            SynapseWeights = new float[EdgeCount];
            if (!TryReadCache())
            {
                BuildRows(file, indices);
                VerifyGraph();
                TryWriteCache();
            }

            // Preserve raw counts. Convert the fraction of each cell's incoming
            // contacts firing together to LIF current, with a low-input floor.
            var incoming = new int[NeuronCount];
            for (int j = 0; j < ConnectionCount; j++)
            {
                int weight = (int)SynapseWeights[j];
                incoming[ColumnIndices[j]] += weight;
                SynapseCount += weight;
            }
            InputGain = new float[NeuronCount];
            for (int i = 0; i < NeuronCount; i++)
                InputGain[i] = 70f / Math.Max(100, incoming[i]);
        }

        private void BuildRows(FileStream file, Dictionary<long, int> indices)
        {
            // The full table includes untraced segments. Keep every directed
            // connection between traced bodies, including self-loops and weight 1.
            var edges = new (int From, int To, int Weight)[EdgeCount];
            int count = 0;
            foreach (var batch in ReadTable(file))
            {
                var pre = ((Int64Array)batch.Column("body_pre")).Values;
                var post = ((Int64Array)batch.Column("body_post")).Values;
                var weights = ((Int64Array)batch.Column("weight")).Values;
                for (int i = 0; i < batch.Length; i++)
                {
                    if (!indices.TryGetValue(pre[i], out int from) || !indices.TryGetValue(post[i], out int to))
                        continue;

                    edges[count++] = (from, to, checked((int)weights[i]));
                    RowPointers[from + 1]++;
                }
            }

            if (count != EdgeCount)
                throw new InvalidDataException($"Unexpected traced connection count: {count}.");

            for (int i = 1; i < RowPointers.Length; i++)
                RowPointers[i] += RowPointers[i - 1];
            var cursor = (int[])RowPointers.Clone();
            foreach (var (from, to, weight) in edges)
            {
                int j = cursor[from]++;
                ColumnIndices[j] = to;
                SynapseWeights[j] = weight;
            }
        }
    }
}
