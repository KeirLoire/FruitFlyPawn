using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace FruitFlyPawn.Neural
{
    /// <summary>
    /// Translates RimWorld game state into sensory neuron input currents.
    /// Each sensory channel maps to a biologically-grounded sensory modality
    /// in Drosophila melanogaster.
    /// </summary>
    public class SensoryEncoder
    {
        private const float MAX_THREAT_DISTANCE = 20f;
        private const float MAX_FOOD_DISTANCE = 30f;
        private const float MAX_SENSORY_CURRENT = 5.0f;
        private const float COMFORTABLE_TEMP_MIN = 10f;
        private const float COMFORTABLE_TEMP_MAX = 35f;
        private const float DAMAGE_IMPULSE_STRENGTH = 8.0f;
        private const float DAMAGE_DECAY = 0.9f;

        private float damageAccumulator;
        private IntVec3 lastThreatPosition = IntVec3.Invalid;
        private IntVec3 lastFoodPosition = IntVec3.Invalid;

        /// <summary>
        /// Direction from the pawn toward the nearest threat, in radians.
        /// Used by MotorDecoder to determine flee direction.
        /// </summary>
        public float ThreatBearing { get; private set; }

        /// <summary>
        /// Direction from the pawn toward the nearest food, in radians.
        /// Used by MotorDecoder to determine foraging direction.
        /// </summary>
        public float FoodBearing { get; private set; }

        /// <summary>
        /// The nearest threat Thing, if any.
        /// </summary>
        public Thing NearestThreat { get; private set; }

        /// <summary>
        /// The nearest food Thing, if any.
        /// </summary>
        public Thing NearestFood { get; private set; }

        /// <summary>
        /// Encode the pawn's current environment into sensory neuron currents.
        /// </summary>
        public void Encode(Pawn pawn, LIFSimulator simulator, ConnectomeGraph graph)
        {
            simulator.ClearInputs();
            NearestThreat = null;
            NearestFood = null;

            if (pawn.Dead || pawn.Map == null)
                return;

            EncodeThreatProximity(pawn, simulator, graph);
            EncodeMotionDetection(pawn, simulator, graph);
            EncodeFoodGradient(pawn, simulator, graph);
            EncodeDangerOlfactory(pawn, simulator, graph);
            EncodeTemperature(pawn, simulator, graph);
            EncodeMechanosensory(pawn, simulator, graph);
            EncodeNociception(pawn, simulator, graph);
        }

        /// <summary>
        /// Notify the encoder that the pawn took damage.
        /// Triggers nociceptor activation on the next encoding cycle.
        /// </summary>
        public void NotifyDamage(float amount)
        {
            damageAccumulator += amount * DAMAGE_IMPULSE_STRENGTH;
        }

        private void EncodeThreatProximity(Pawn pawn, LIFSimulator simulator, ConnectomeGraph graph)
        {
            if (!graph.SensoryNeurons.ContainsKey(SensoryChannel.VisualLooming))
                return;

            // Find nearest hostile pawn or threat
            float nearestDist = MAX_THREAT_DISTANCE;
            Thing nearestThreat = null;

            List<IAttackTarget> threats = pawn.Map.attackTargetsCache.GetPotentialTargetsFor(pawn);
            for (int i = 0; i < threats.Count; i++)
            {
                Thing threat = threats[i].Thing;
                if (threat == null || threat.Destroyed)
                    continue;

                float dist = pawn.Position.DistanceTo(threat.Position);
                if (dist < nearestDist)
                {
                    nearestDist = dist;
                    nearestThreat = threat;
                }
            }

            if (nearestThreat != null)
            {
                NearestThreat = nearestThreat;
                lastThreatPosition = nearestThreat.Position;

                // Looming response: stronger as threat gets closer (inverse distance)
                // This mimics LC4/LPLC2 looming detector neurons in Drosophila
                float activation = 1.0f - (nearestDist / MAX_THREAT_DISTANCE);
                activation = Math.Max(0f, Math.Min(1f, activation));
                float current = activation * MAX_SENSORY_CURRENT;

                // Compute bearing angle
                ThreatBearing = (float)Math.Atan2(
                    nearestThreat.Position.z - pawn.Position.z,
                    nearestThreat.Position.x - pawn.Position.x);

                InjectToChannel(simulator, graph, SensoryChannel.VisualLooming, current);
            }
        }

        private void EncodeMotionDetection(Pawn pawn, LIFSimulator simulator, ConnectomeGraph graph)
        {
            if (!graph.SensoryNeurons.ContainsKey(SensoryChannel.VisualMotion))
                return;

            // Detect moving things nearby (pawns, projectiles)
            float motionSignal = 0f;
            var nearbyPawns = pawn.Map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < nearbyPawns.Count; i++)
            {
                Pawn other = nearbyPawns[i];
                if (other == pawn || other.Dead)
                    continue;

                float dist = pawn.Position.DistanceTo(other.Position);
                if (dist < 15f && other.pather != null && other.pather.Moving)
                {
                    motionSignal += (1.0f - dist / 15f) * 0.5f;
                }
            }

            motionSignal = Math.Min(motionSignal, 1.0f);
            if (motionSignal > 0.01f)
            {
                InjectToChannel(simulator, graph, SensoryChannel.VisualMotion, motionSignal * MAX_SENSORY_CURRENT * 0.5f);
            }
        }

        private void EncodeFoodGradient(Pawn pawn, LIFSimulator simulator, ConnectomeGraph graph)
        {
            if (!graph.SensoryNeurons.ContainsKey(SensoryChannel.OlfactoryFood))
                return;

            // Find nearest accessible food
            Thing bestFood = GenClosest.ClosestThingReachable(
                pawn.Position,
                pawn.Map,
                ThingRequest.ForGroup(ThingRequestGroup.FoodSourceNotPlantOrTree),
                Verse.AI.PathEndMode.ClosestTouch,
                TraverseParms.For(pawn),
                MAX_FOOD_DISTANCE,
                t => t.def.IsNutritionGivingIngestible && pawn.RaceProps.CanEverEat(t));

            if (bestFood != null)
            {
                NearestFood = bestFood;
                lastFoodPosition = bestFood.Position;

                float dist = pawn.Position.DistanceTo(bestFood.Position);
                float activation = 1.0f - (dist / MAX_FOOD_DISTANCE);
                activation = Math.Max(0f, Math.Min(1f, activation));

                // Hunger amplifies food scent sensitivity
                Need_Food foodNeed = pawn.needs?.food;
                float hungerMultiplier = 1.0f;
                if (foodNeed != null)
                {
                    hungerMultiplier = 1.0f + (1.0f - foodNeed.CurLevelPercentage) * 2.0f;
                }

                float current = activation * MAX_SENSORY_CURRENT * 0.7f * hungerMultiplier;

                FoodBearing = (float)Math.Atan2(
                    bestFood.Position.z - pawn.Position.z,
                    bestFood.Position.x - pawn.Position.x);

                InjectToChannel(simulator, graph, SensoryChannel.OlfactoryFood, current);
            }
        }

        private void EncodeDangerOlfactory(Pawn pawn, LIFSimulator simulator, ConnectomeGraph graph)
        {
            if (!graph.SensoryNeurons.ContainsKey(SensoryChannel.OlfactoryDanger))
                return;

            // Fire/smoke detection via olfactory danger channel
            float dangerSignal = 0f;
            List<Thing> fires = pawn.Map.listerThings.ThingsOfDef(ThingDefOf.Fire);
            for (int i = 0; i < fires.Count; i++)
            {
                float dist = pawn.Position.DistanceTo(fires[i].Position);
                if (dist < 15f)
                {
                    dangerSignal += (1.0f - dist / 15f) * 0.3f;
                }
            }

            dangerSignal = Math.Min(dangerSignal, 1.0f);
            if (dangerSignal > 0.01f)
            {
                InjectToChannel(simulator, graph, SensoryChannel.OlfactoryDanger, dangerSignal * MAX_SENSORY_CURRENT * 0.6f);
            }
        }

        private void EncodeTemperature(Pawn pawn, LIFSimulator simulator, ConnectomeGraph graph)
        {
            if (!graph.SensoryNeurons.ContainsKey(SensoryChannel.Thermosensory))
                return;

            float ambientTemp = pawn.AmbientTemperature;
            float discomfort = 0f;

            if (ambientTemp < COMFORTABLE_TEMP_MIN)
                discomfort = (COMFORTABLE_TEMP_MIN - ambientTemp) / 30f;
            else if (ambientTemp > COMFORTABLE_TEMP_MAX)
                discomfort = (ambientTemp - COMFORTABLE_TEMP_MAX) / 30f;

            discomfort = Math.Min(discomfort, 1.0f);
            if (discomfort > 0.01f)
            {
                InjectToChannel(simulator, graph, SensoryChannel.Thermosensory, discomfort * MAX_SENSORY_CURRENT * 0.4f);
            }
        }

        private void EncodeMechanosensory(Pawn pawn, LIFSimulator simulator, ConnectomeGraph graph)
        {
            if (!graph.SensoryNeurons.ContainsKey(SensoryChannel.Mechanosensory))
                return;

            // Wind / weather effects as mechanosensory input
            float weatherSignal = 0f;
            if (pawn.Map.weatherManager?.curWeather != null)
            {
                WeatherDef weather = pawn.Map.weatherManager.curWeather;

                // Use rain rate as a proxy for mechanosensory stimulation
                // FoggyRain has significant rain, Fog is lighter
                if (weather == WeatherDefOf.FoggyRain)
                {
                    weatherSignal = 0.5f;
                }
                else if (weather == WeatherDefOf.Fog)
                {
                    weatherSignal = 0.15f;
                }
                else if (weather != WeatherDefOf.Clear)
                {
                    // Other non-clear weather (modded weathers, anomaly weather, etc.)
                    weatherSignal = 0.3f;
                }
            }

            if (weatherSignal > 0.01f)
            {
                InjectToChannel(simulator, graph, SensoryChannel.Mechanosensory, weatherSignal * MAX_SENSORY_CURRENT * 0.3f);
            }
        }

        private void EncodeNociception(Pawn pawn, LIFSimulator simulator, ConnectomeGraph graph)
        {
            if (!graph.SensoryNeurons.ContainsKey(SensoryChannel.Nociceptor))
                return;

            // Decay damage accumulator
            if (damageAccumulator > 0.01f)
            {
                float current = Math.Min(damageAccumulator, MAX_SENSORY_CURRENT * 2f);
                InjectToChannel(simulator, graph, SensoryChannel.Nociceptor, current);
                damageAccumulator *= DAMAGE_DECAY;
            }
        }

        private void InjectToChannel(LIFSimulator simulator, ConnectomeGraph graph, SensoryChannel channel, float current)
        {
            if (!graph.SensoryNeurons.TryGetValue(channel, out List<int> neurons))
                return;

            for (int i = 0; i < neurons.Count; i++)
            {
                simulator.InjectCurrent(neurons[i], current);
            }
        }
    }
}
