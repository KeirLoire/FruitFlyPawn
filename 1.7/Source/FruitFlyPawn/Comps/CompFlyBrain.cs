using System;
using FruitFlyPawn.Neural;
using RimWorld;
using Verse;
using Verse.AI;

namespace FruitFlyPawn
{
    /// <summary>
    /// ThingComp that owns and drives the connectome neural simulation.
    /// Attached to the fruit fly pawn via CompProperties_FlyBrain in XML.
    /// 
    /// Each tick interval:
    /// 1. SensoryEncoder reads game state → input currents
    /// 2. LIFSimulator runs N integration steps
    /// 3. MotorDecoder reads motor neuron spike rates → FlyAction
    /// 
    /// The resulting FlyAction is consumed by JobGiver_FruitFlyPawn
    /// to determine the pawn's next job.
    /// </summary>
    public class CompFlyBrain : ThingComp
    {
        private ConnectomeGraph connectome;
        private LIFSimulator simulator;
        private SensoryEncoder encoder;
        private MotorDecoder decoder;

        private int tickCounter;
        private bool initialized;

        public CompProperties_FlyBrain Props => (CompProperties_FlyBrain)props;
        public MotorDecoder Decoder => decoder;
        public SensoryEncoder Encoder => encoder;
        public LIFSimulator Simulator => simulator;
        public ConnectomeGraph Connectome => connectome;
        public bool IsInitialized => initialized;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            InitializeIfNeeded();
        }

        private void InitializeIfNeeded()
        {
            if (initialized)
                return;

            try
            {
                connectome = FruitFlyPawnMod.MaleCns ?? ConnectomeGraph.GenerateSyntheticSubcircuit(Props.neuronCount);
                simulator = new LIFSimulator(connectome.NeuronCount);
                encoder = new SensoryEncoder();
                decoder = new MotorDecoder();
                initialized = true;

                Log.Message($"[FruitFlyPawn] Neural simulation initialized for {parent.LabelShort}: " +
                    $"{connectome.NeuronCount} neurons, {connectome.SynapseCount} synapses");
            }
            catch (Exception ex)
            {
                Log.Error($"[FruitFlyPawn] Failed to initialize neural simulation: {ex}");
            }
        }

        public override void CompTick()
        {
            base.CompTick();

            Pawn pawn = parent as Pawn;
            if (!initialized || pawn == null || pawn.Dead || pawn.Map == null)
                return;

            tickCounter++;
            if (tickCounter < Props.ticksPerDecision)
                return;

            tickCounter = 0;

            // Run the neural simulation pipeline
            try
            {
                // Step 1: Encode sensory inputs from game state
                encoder.Encode(pawn, simulator, connectome);

                // Step 2: Run LIF simulation steps
                simulator.RunSteps(connectome, Props.lifStepsPerTick);

                // Step 3: Decode motor outputs into action
                decoder.Decode(simulator, connectome, encoder);
                RespondToDecision(pawn);
            }
            catch (Exception ex)
            {
                Log.ErrorOnce($"[FruitFlyPawn] Neural simulation error: {ex.Message}", parent.thingIDNumber ^ 0x4F4C5942);
            }
        }

        private void RespondToDecision(Pawn pawn)
        {
            if (decoder.CurrentAction == FlyAction.None || pawn.jobs?.curJob == null
                || !pawn.Spawned || pawn.DeadOrDowned || pawn.InMentalState || pawn.CurJob.playerForced)
                return;

            if (pawn.CurJobDef == FlyDefOf.FlyIdle)
            {
                pawn.jobs.CheckForJobOverride();
                return;
            }

            // A winning sprint may last just one decision, shorter than the
            // constant tree's polling interval. Never cancel work for a failed job.
            Job sprint = ThinkNode_FlyEmergency.TryMakeSprint(pawn, this);
            if (sprint != null)
                pawn.jobs.StartJob(sprint, JobCondition.InterruptForced);
        }

        public override void PostPostApplyDamage(DamageInfo dinfo, float totalDamageDealt)
        {
            base.PostPostApplyDamage(dinfo, totalDamageDealt);

            // Remember the stimulus only. A hit never orders a job.
            if (initialized && totalDamageDealt > 0)
            {
                encoder.NotifyDamage(totalDamageDealt, dinfo.Instigator, dinfo.Angle);
            }
        }

        public override string CompInspectStringExtra()
        {
            if (!initialized || decoder == null)
                return null;

            string source = connectome.IsMaleCns ? "MaleCNS v1.0" : "Synthetic";
            string action = decoder.CurrentAction == FlyAction.None ? "No winner" : decoder.CurrentAction.ToString();
            string state = $"Neural state: {action} ({source})";
            return parent is Pawn { IsFreeColonist: true } ? $"{state}\n{FlyOrders.Refusal}" : state;
        }
    }
}
