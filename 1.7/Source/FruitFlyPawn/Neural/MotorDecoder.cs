using System;
using System.Collections.Generic;
using Verse;

namespace FruitFlyPawn.Neural
{
    /// <summary>
    /// The action selected by the motor decoder from connectome neuron activity.
    /// </summary>
    public enum FlyAction
    {
        None = 0,
        MoveForward = 1,
        TurnAndMove = 2,
        Flee = 3,
        Forage = 4,
        Attack = 5,
        Groom = 6,
        Drink = 7,
        UseToilet = 8,
        SeekLight = 9,
        Sleep = 10,
        SeekCooler = 11,
        SeekWarmer = 12,
        SeekComfort = 13,
        SeekBeauty = 14,
        SeekIndoors = 15,
        SeekOutdoors = 16
    }

    /// <summary>
    /// Reads motor neuron spike rates from the LIF simulator and
    /// translates them into actionable game decisions.
    /// 
    /// The decoder implements a winner-take-all selection mechanism:
    /// the motor channel with the highest spike rate above threshold
    /// determines the pawn's next action.
    /// </summary>
    public class MotorDecoder
    {
        private readonly List<(FlyAction action, float heading)> leaders = new();
        private bool lastAlarmWasThermal;
        private float? walkingHeading;

        /// <summary>
        /// The currently dominant action determined by motor neuron activity.
        /// </summary>
        public FlyAction CurrentAction { get; private set; } = FlyAction.None;

        /// <summary>
        /// Heading angle in radians for movement actions.
        /// Determined by the asymmetry between left and right turn neurons.
        /// </summary>
        public float HeadingAngle { get; private set; }

        /// <summary>
        /// Raw activation levels for each motor channel (0-1 range).
        /// Useful for debugging and UI overlay.
        /// </summary>
        public Dictionary<MotorChannel, float> ChannelActivations { get; private set; }

        /// <summary>
        /// Source of the strongest escape stimulus, if it is still present.
        /// </summary>
        public Thing ThreatSource { get; set; }

        /// <summary>
        /// Reference to the nearest food, provided by SensoryEncoder.
        /// Used for foraging targeting.
        /// </summary>
        public Thing FoodTarget { get; set; }

        /// <summary>
        /// Reference to the nearest attack target.
        /// </summary>
        public Thing AttackTarget { get; set; }

        public MotorDecoder()
        {
            ChannelActivations = new Dictionary<MotorChannel, float>();
            foreach (MotorChannel channel in Enum.GetValues(typeof(MotorChannel)))
            {
                ChannelActivations[channel] = 0f;
            }
        }

        /// <summary>
        /// Decode motor neuron activity into a concrete action.
        /// Called after the LIF simulator has completed its steps.
        /// </summary>
        public void Decode(LIFSimulator simulator, ConnectomeGraph graph, SensoryEncoder encoder)
        {
            // Read spike rates for each motor channel
            foreach (MotorChannel channel in Enum.GetValues(typeof(MotorChannel)))
            {
                if (graph.MotorNeurons.TryGetValue(channel, out List<int> neurons))
                {
                    ChannelActivations[channel] = simulator.GetGroupSpikeRate(neurons);
                }
                else
                {
                    ChannelActivations[channel] = 0f;
                }
            }

            // Only actions with the necessary targets and drives can compete.
            if (encoder.NearestThreat == null)
                ChannelActivations[MotorChannel.Attack] = 0f;
            if (encoder.Hunger <= 0f || encoder.NearestFood == null)
                ChannelActivations[MotorChannel.Forage] = 0f;
            if (encoder.ThirstDrive <= 0f)
                ChannelActivations[MotorChannel.Drink] = 0f;
            if (encoder.BladderDrive <= 0f)
                ChannelActivations[MotorChannel.UseToilet] = 0f;
            if (!encoder.LightTarget.IsValid)
                ChannelActivations[MotorChannel.SeekLight] = 0f;
            if (!encoder.ThermalTarget.IsValid || !encoder.Temperature.TooHot)
                ChannelActivations[MotorChannel.SeekCooler] = 0f;
            if (!encoder.ThermalTarget.IsValid || !encoder.Temperature.TooCold)
                ChannelActivations[MotorChannel.SeekWarmer] = 0f;
            if (encoder.SleepPressure <= 0f)
                ChannelActivations[MotorChannel.Sleep] = 0f;
            foreach (var place in encoder.Places)
                if (!place.Target.IsValid)
                    ChannelActivations[place.Motor] = 0f;

            // After reaching relief, don't reinterpret a lingering thermal
            // response as directionless flight. A new alarm takes over at once.
            if (encoder.HasDanger)
                lastAlarmWasThermal = encoder.ThermalEscape;
            else if (lastAlarmWasThermal)
            {
                lastAlarmWasThermal = ChannelActivations[MotorChannel.GiantFiber] > NeuralConstants.MOTOR_ACTIVATION_THRESHOLD;
                ChannelActivations[MotorChannel.GiantFiber] = 0f;
            }

            // Transfer targeting info from encoder
            ThreatSource = encoder.EscapeSource;
            FoodTarget = encoder.NearestFood;
            AttackTarget = encoder.NearestThreat; // Never attack solely because something caused damage.

            // Every action, including escape, competes at the same threshold.
            leaders.Clear();
            float bestActivation = 0f;
            void Consider(MotorChannel channel, FlyAction action, float heading = 0f)
            {
                float activation = ChannelActivations[channel];
                if (activation <= NeuralConstants.MOTOR_ACTIVATION_THRESHOLD || activation < bestActivation)
                    return;

                if (activation > bestActivation)
                {
                    bestActivation = activation;
                    leaders.Clear();
                }
                leaders.Add((action, heading));
            }

            // Bearings are measured counterclockwise from east. Targeted actions
            // have their own bearings and must not overwrite the last walking turn.
            float forward = walkingHeading ?? encoder.FacingAngle;
            Consider(MotorChannel.GiantFiber, FlyAction.Flee, encoder.EscapeHeading ?? forward);
            Consider(MotorChannel.Attack, FlyAction.Attack, encoder.ThreatBearing);
            Consider(MotorChannel.Forage, FlyAction.Forage, encoder.FoodBearing);
            Consider(MotorChannel.ForwardWalk, FlyAction.MoveForward, forward);

            // The two turn channels contribute one action, with a signed heading.
            float left = ChannelActivations[MotorChannel.TurnLeft];
            float right = ChannelActivations[MotorChannel.TurnRight];
            Consider(left > right ? MotorChannel.TurnLeft : MotorChannel.TurnRight,
                FlyAction.TurnAndMove, MathF.IEEERemainder(forward + (left - right) * MathF.PI * 0.5f, MathF.Tau));

            Consider(MotorChannel.Groom, FlyAction.Groom);
            Consider(MotorChannel.Drink, FlyAction.Drink);
            Consider(MotorChannel.UseToilet, FlyAction.UseToilet);
            Consider(MotorChannel.Sleep, FlyAction.Sleep);
            Consider(MotorChannel.SeekCooler, FlyAction.SeekCooler, encoder.ThermalBearing);
            Consider(MotorChannel.SeekWarmer, FlyAction.SeekWarmer, encoder.ThermalBearing);
            Consider(MotorChannel.SeekLight, FlyAction.SeekLight, encoder.LightBearing);
            foreach (var place in encoder.Places)
                Consider(place.Motor, place.Action, place.Bearing);

            if (leaders.Count > 0)
            {
                // Only exact ties use the game's RNG so the first channel has no advantage.
                int winner = leaders.Count == 1 ? 0 : Rand.Range(0, leaders.Count);
                (CurrentAction, HeadingAngle) = leaders[winner];
                if (CurrentAction is FlyAction.MoveForward or FlyAction.TurnAndMove)
                    walkingHeading = HeadingAngle;
                return;
            }

            CurrentAction = FlyAction.None;
            HeadingAngle = forward;
        }

        /// <summary>
        /// Get a human-readable debug string of current motor channel activations.
        /// </summary>
        public string GetDebugString()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"Action: {CurrentAction} | Heading: {HeadingAngle:F2} rad");
            foreach (var kvp in ChannelActivations)
            {
                int barLength = (int)(kvp.Value * 20);
                string bar = new string('█', Math.Min(barLength, 20));
                sb.AppendLine($"  {kvp.Key,-15} {kvp.Value:F3} {bar}");
            }
            return sb.ToString();
        }
    }
}
