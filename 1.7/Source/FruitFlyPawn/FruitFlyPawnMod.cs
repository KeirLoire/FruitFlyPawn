using System;
using System.IO;
using System.Reflection;
using FruitFlyPawn.Neural;
using Verse;

namespace FruitFlyPawn
{
    public class FruitFlyPawnMod : Mod
    {
        // Only the wiring is shared. Each pawn owns its own LIF state.
        internal static ConnectomeGraph MaleCns { get; private set; }
        internal static bool BadHygieneActive { get; private set; }

        public FruitFlyPawnMod(ModContentPack content) : base(content)
        {
            var harmony = new HarmonyLib.Harmony("keirloire.fruitflypawn");
            harmony.PatchAll(Assembly.GetExecutingAssembly());

            BadHygieneActive = ModLister.GetActiveModWithIdentifier("Dubwise.DubsBadHygiene", true) != null
                || ModLister.GetActiveModWithIdentifier("Dubwise.DubsBadHygiene.Lite", true) != null;
            if (BadHygieneActive)
                HygieneNeeds.PatchJobPriorities(harmony);

            MaleCns = null;
            string directory = Path.Combine(content.RootDir, "1.7", "Assemblies");
            string[] files = { ConnectomeGraph.AnnotationsFile, ConnectomeGraph.TransmittersFile, ConnectomeGraph.WeightsFile };
            var missing = Array.FindAll(files, name => !File.Exists(Path.Combine(directory, name)));
            if (missing.Length == files.Length)
                Log.Message("[FruitFlyPawn] No MaleCNS files found. Using the standalone synthetic network.");
            else if (missing.Length > 0)
                Log.Warning($"[FruitFlyPawn] Incomplete MaleCNS dataset in {directory}. Missing {string.Join(", ", missing)}. Using the synthetic network.");
            else
                LongEventHandler.QueueLongEvent(() => LoadConnectome(directory), "LoadingLongEvent", true, null);
        }

        private static void LoadConnectome(string directory)
        {
            try
            {
                MaleCns = ConnectomeGraph.LoadMaleCns(directory);
                Log.Message($"[FruitFlyPawn] MaleCNS v1.0 loaded: {MaleCns.NeuronCount} traced bodies, " +
                    $"{MaleCns.ConnectionCount} connections, {MaleCns.SynapseCount} synapses.");
            }
            catch (Exception ex)
            {
                Log.Warning($"[FruitFlyPawn] Cannot load MaleCNS from {directory}. Using the synthetic network. {ex}");
            }
        }
    }
}
