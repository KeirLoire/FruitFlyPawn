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
        Rest = 6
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
        /// Reference to the nearest threat, provided by SensoryEncoder.
        /// Used for flee targeting.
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

            // Transfer targeting info from encoder
            ThreatSource = encoder.NearestThreat;
            FoodTarget = encoder.NearestFood;
            AttackTarget = encoder.NearestThreat; // Reuse threat as attack target

            // Priority 1: Giant Fiber emergency escape (highest priority, hardwired)
            if (ChannelActivations[MotorChannel.GiantFiber] >= NeuralConstants.EMERGENCY_THRESHOLD)
            {
                CurrentAction = FlyAction.Flee;
                // Flee direction: away from threat
                HeadingAngle = encoder.ThreatBearing + (float)Math.PI; // Opposite direction
                return;
            }

            // Priority 2: Winner-take-all among remaining motor channels
            float bestActivation = NeuralConstants.MOTOR_ACTIVATION_THRESHOLD;
            FlyAction bestAction = FlyAction.None;
            float bestHeading = 0f;

            // Check flee (sub-emergency, still above threshold)
            float fleeActivation = ChannelActivations[MotorChannel.GiantFiber];
            if (fleeActivation > bestActivation)
            {
                bestActivation = fleeActivation;
                bestAction = FlyAction.Flee;
                bestHeading = encoder.ThreatBearing + (float)Math.PI;
            }

            // Check attack
            float attackActivation = ChannelActivations[MotorChannel.Attack];
            if (attackActivation > bestActivation)
            {
                bestActivation = attackActivation;
                bestAction = FlyAction.Attack;
                bestHeading = encoder.ThreatBearing;
            }

            // Check foraging
            float forageActivation = ChannelActivations[MotorChannel.Forage];
            if (forageActivation > bestActivation)
            {
                bestActivation = forageActivation;
                bestAction = FlyAction.Forage;
                bestHeading = encoder.FoodBearing;
            }

            // Check forward movement
            float forwardActivation = ChannelActivations[MotorChannel.ForwardWalk];
            if (forwardActivation > bestActivation)
            {
                bestActivation = forwardActivation;
                bestAction = FlyAction.MoveForward;
            }

            // Check turning (compute heading from left/right asymmetry)
            float leftActivation = ChannelActivations[MotorChannel.TurnLeft];
            float rightActivation = ChannelActivations[MotorChannel.TurnRight];
            float turnActivation = Math.Max(leftActivation, rightActivation);
            if (turnActivation > bestActivation)
            {
                bestActivation = turnActivation;
                bestAction = FlyAction.TurnAndMove;
                // Heading bias: positive = right, negative = left
                float turnBias = (rightActivation - leftActivation) * (float)Math.PI * 0.5f;
                bestHeading = HeadingAngle + turnBias;
            }

            // Check grooming/rest
            float groomActivation = ChannelActivations[MotorChannel.Groom];
            if (groomActivation > bestActivation)
            {
                bestActivation = groomActivation;
                bestAction = FlyAction.Rest;
            }

            // If nothing above threshold, default to rest or wander
            if (bestAction == FlyAction.None)
            {
                // Low neural activity → rest/groom
                float totalActivity = 0f;
                foreach (var kvp in ChannelActivations)
                    totalActivity += kvp.Value;

                if (totalActivity < 0.1f)
                    bestAction = FlyAction.Rest;
                else
                    bestAction = FlyAction.MoveForward; // Default to gentle wandering
            }

            CurrentAction = bestAction;
            HeadingAngle = bestHeading;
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
