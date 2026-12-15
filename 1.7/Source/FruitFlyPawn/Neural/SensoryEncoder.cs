using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace FruitFlyPawn.Neural
{
    /// <summary>
    /// Translates RimWorld game state into sensory neuron input currents.
    /// The mappings from game needs to sensory channels are gameplay choices.
    /// </summary>
    public class SensoryEncoder
    {
        private const float MAX_THREAT_DISTANCE = 20f;
        private const float MAX_FOOD_DISTANCE = 30f;
        private const float MAX_SENSORY_CURRENT = 5.0f;
        private const float LIGHT_RADIUS = 5f;
        private const float MIN_LIGHT_CONTRAST = 0.1f;
        private const float DAMAGE_FOR_FULL_SIGNAL = 6f;
        private const float DAMAGE_DECAY = 0.9f;

        private float injury;
        private Thing injurySource;
        private float? impactHeading;
        private float dangerSignal;
        private float dangerGain;
        private float motionGain;
        private float pain;

        internal readonly PlaceNeed[] Places =
        {
            new(SensoryChannel.Comfort, MotorChannel.SeekComfort, FlyAction.SeekComfort),
            new(SensoryChannel.Beauty, MotorChannel.SeekBeauty, FlyAction.SeekBeauty),
            new(SensoryChannel.Indoors, MotorChannel.SeekIndoors, FlyAction.SeekIndoors),
            new(SensoryChannel.Outdoors, MotorChannel.SeekOutdoors, FlyAction.SeekOutdoors)
        };

        internal float Hunger { get; private set; }
        internal float ThirstDrive { get; private set; }
        internal float BladderDrive { get; private set; }
        internal float SleepPressure { get; private set; }

        internal float FacingAngle { get; private set; }
        public float AmbientLight { get; private set; }
        public IntVec3 LightTarget { get; private set; } = IntVec3.Invalid;
        internal float LightBearing { get; private set; }

        internal ThermalSense Temperature { get; private set; }
        internal IntVec3 ThermalTarget { get; private set; } = IntVec3.Invalid;
        internal float ThermalBearing { get; private set; }
        internal bool ThermalEscape { get; private set; }

        // Direction and target are useful only if escape wins in the motor decoder.
        public Thing EscapeSource { get; private set; }
        public float? EscapeHeading { get; private set; }
        internal bool HasDanger => dangerSignal > 0f;

        /// <summary>
        /// Direction from the pawn toward the nearest threat, in radians.
        /// Used by MotorDecoder to orient attacks.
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
            EscapeSource = null;
            EscapeHeading = null;
            dangerSignal = 0f;
            Hunger = ThirstDrive = BladderDrive = SleepPressure = 0f;
            AmbientLight = LightBearing = 0f;
            LightTarget = IntVec3.Invalid;
            Temperature = default;
            ThermalTarget = IntVec3.Invalid;
            ThermalBearing = 0f;
            ThermalEscape = false;

            if (pawn.Dead || pawn.Map == null)
            {
                foreach (var place in Places)
                    place.Clear();
                return;
            }

            var facing = pawn.Rotation.FacingCell;
            FacingAngle = MathF.Atan2(facing.z, facing.x);
            EncodeLight(pawn, simulator, graph);
            ReadBodyState(pawn);
            if (Hunger > 0f)
                InjectToChannel(simulator, graph, SensoryChannel.Hunger, MAX_SENSORY_CURRENT * Hunger);
            foreach (var place in Places)
            {
                float drive = place.Sample(pawn);
                if (drive > 0f)
                    InjectToChannel(simulator, graph, place.Input, MAX_SENSORY_CURRENT * drive);
            }
            if (SleepPressure > 0f)
                InjectToChannel(simulator, graph, SensoryChannel.SleepPressure, MAX_SENSORY_CURRENT * SleepPressure);
            if (ThirstDrive > 0f)
                InjectToChannel(simulator, graph, SensoryChannel.Thirst, MAX_SENSORY_CURRENT * ThirstDrive);
            if (BladderDrive > 0f)
                InjectToChannel(simulator, graph, SensoryChannel.Bladder, MAX_SENSORY_CURRENT * BladderDrive);
            EncodeThreatProximity(pawn);
            EncodeMotionDetection(pawn, simulator, graph);
            EncodeFoodGradient(pawn, simulator, graph);
            EncodeDangerOlfactory(pawn, simulator, graph);
            EncodeMechanosensory(pawn, simulator, graph);
            EncodeInjury(pawn, simulator, graph);
            EncodeTemperature(pawn, simulator, graph);

            // Reuse the looming input for salient hazards. Neither this signal
            // nor pain writes to a motor neuron or selects a flee job.
            InjectToChannel(simulator, graph, SensoryChannel.VisualLooming,
                MAX_SENSORY_CURRENT * dangerSignal * dangerGain);
        }

        private void ReadBodyState(Pawn pawn)
        {
            var needs = pawn.needs;
            Hunger = 1f - Math.Clamp(needs?.food?.CurLevelPercentage ?? 1f, 0f, 1f);
            float rest = Math.Clamp(needs?.rest?.CurLevelPercentage ?? 1f, 0f, 1f);
            pain = Math.Clamp(pawn.health?.hediffSet?.PainTotal ?? 0f, 0f, 1f);

            // These gains translate RimWorld needs into sensory sensitivity.
            // They don't change the shared wiring or add fictitious stimuli.
            dangerGain = 1f + 0.25f * pain;
            motionGain = 0.5f + 0.5f * rest;

            // Darkness amplifies fatigue. Even in daylight a very tired pawn
            // can build enough pressure to activate the sleep readout.
            float fatigue = 1f - rest;
            SleepPressure = Math.Clamp(fatigue * fatigue * (2f - 1.25f * AmbientLight), 0f, 1f);

            if (needs == null || !pawn.IsFreeColonist)
                return;

            ThirstDrive = HygieneNeeds.Drive(needs, FlyAction.Drink);
            BladderDrive = HygieneNeeds.Drive(needs, FlyAction.UseToilet);
        }

        private void EncodeLight(Pawn pawn, LIFSimulator simulator, ConnectomeGraph graph)
        {
            // Ground glow includes sky, roofing and local light sources.
            var map = pawn.Map;
            var origin = pawn.Position;
            AmbientLight = map.glowGrid.GroundGlowAt(origin);
            InjectToChannel(simulator, graph, SensoryChannel.AmbientLight, MAX_SENSORY_CURRENT * AmbientLight);

            // Nearest first, so equal brightness never pulls the pawn farther
            // into a lit area. Ignore small variations and uniform lighting.
            float minGlow = AmbientLight + MIN_LIGHT_CONTRAST;
            if (minGlow > 1f)
                return;

            float bestGlow = AmbientLight;
            int count = GenRadial.NumCellsInRadius(LIGHT_RADIUS);
            for (int i = 1; i < count; i++)
            {
                var cell = origin + GenRadial.RadialPattern[i];
                if (!cell.InBounds(map))
                    continue;
                float glow = map.glowGrid.GroundGlowAt(cell);
                if (glow < minGlow || glow <= bestGlow || !CanSeeLightTarget(pawn, cell))
                    continue;
                bestGlow = glow;
                LightTarget = cell;
                if (bestGlow >= 1f)
                    break;
            }

            if (!LightTarget.IsValid)
                return;

            LightBearing = MathF.Atan2(LightTarget.z - origin.z, LightTarget.x - origin.x);
            // Keep moderate contrasts perceptible as the pawn approaches a lamp.
            InjectToChannel(simulator, graph, SensoryChannel.LightContrast,
                MAX_SENSORY_CURRENT * MathF.Sqrt(bestGlow - AmbientLight));
        }

        private static bool CanSeeLightTarget(Pawn pawn, IntVec3 cell)
        {
            var map = pawn.Map;
            return cell.Standable(map) && !cell.ContainsStaticFire(map) && !cell.IsForbidden(pawn)
                && GenSight.LineOfSight(pawn.Position, cell, map, skipFirstCell: true);
        }

        internal bool LightTargetStillValid(Pawn pawn)
        {
            // The pawn may have moved or the lamp may have switched off
            // between the last sensory sample and the next job request.
            var grid = pawn.Map.glowGrid;
            return LightTarget.IsValid && LightTarget.InBounds(pawn.Map)
                && pawn.Position.DistanceToSquared(LightTarget) <= LIGHT_RADIUS * LIGHT_RADIUS
                && grid.GroundGlowAt(LightTarget) >= grid.GroundGlowAt(pawn.Position) + MIN_LIGHT_CONTRAST
                && CanSeeLightTarget(pawn, LightTarget);
        }

        internal bool ThermalTargetStillValid(Pawn pawn, bool emergency)
        {
            var current = new ThermalSense(pawn);
            return (!emergency || current.Alarm > 0f)
                && current.TooHot == Temperature.TooHot && current.TooCold == Temperature.TooCold
                && current.StillImproves(pawn, ThermalTarget);
        }

        private float Visibility(Pawn pawn, IntVec3 subject)
        {
            if (!GenSight.LineOfSight(pawn.Position, subject, pawn.Map, skipFirstCell: true))
                return 0f;
            float light = (AmbientLight + pawn.Map.glowGrid.GroundGlowAt(subject)) * 0.5f;
            return 0.25f + 0.75f * MathF.Sqrt(light);
        }

        public void NotifyDamage(float amount, Thing source = null, float angle = -1f)
        {
            if (amount <= 0f)
                return;

            injury = Math.Min(1f, injury + amount / DAMAGE_FOR_FULL_SIGNAL);
            injurySource = source;
            // RimWorld's travel angle starts at north. The decoder uses radians from east.
            impactHeading = angle >= 0f ? (90f - angle) * MathF.PI / 180f : null;
        }

        private void SenseDanger(Pawn pawn, float strength, Thing source, float? heading = null)
        {
            if (strength < dangerSignal)
                return;

            dangerSignal = strength;
            if (source != null && source != pawn && source.Spawned && source.Map == pawn.Map
                && source.Position != pawn.Position)
            {
                EscapeSource = source;
                EscapeHeading = MathF.Atan2(pawn.Position.z - source.Position.z, pawn.Position.x - source.Position.x);
            }
            else
            {
                EscapeSource = null;
                EscapeHeading = heading;
            }
        }

        internal static bool CanAttack(Pawn pawn, Thing target) =>
            target is IAttackTarget attackTarget && target != pawn && target.Spawned
            && target.Map == pawn.Map && target is not Pawn { DeadOrDowned: true }
            && !attackTarget.ThreatDisabled(pawn)
            && pawn.CanReach(target, PathEndMode.Touch, Danger.Deadly);

        private void EncodeThreatProximity(Pawn pawn)
        {
            // Even an unreachable threat can stimulate escape.
            float nearestDist = MAX_THREAT_DISTANCE;

            List<IAttackTarget> threats = pawn.Map.attackTargetsCache.GetPotentialTargetsFor(pawn);
            for (int i = 0; i < threats.Count; i++)
            {
                Thing threat = threats[i].Thing;
                if (threat == null || !threat.Spawned || threat.Map != pawn.Map)
                    continue;

                float dist = pawn.Position.DistanceTo(threat.Position);
                if (dist >= MAX_THREAT_DISTANCE)
                    continue;
                float visibility = Visibility(pawn, threat.Position);
                if (visibility <= 0f)
                    continue;

                SenseDanger(pawn, (1f - dist / MAX_THREAT_DISTANCE) * visibility, threat);
                if (dist < nearestDist && CanAttack(pawn, threat))
                {
                    nearestDist = dist;
                    NearestThreat = threat;
                }
            }

            if (NearestThreat != null)
            {
                // Compute bearing angle
                ThreatBearing = (float)Math.Atan2(
                    NearestThreat.Position.z - pawn.Position.z,
                    NearestThreat.Position.x - pawn.Position.x);
            }
        }

        private void EncodeMotionDetection(Pawn pawn, LIFSimulator simulator, ConnectomeGraph graph)
        {
            if (!graph.SensoryNeurons.ContainsKey(SensoryChannel.VisualMotion))
                return;

            // Detect nearby moving pawns.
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
                    motionSignal += (1f - dist / 15f) * 0.5f * Visibility(pawn, other.Position);
                }
            }

            motionSignal = Math.Min(motionSignal, 1.0f);
            if (motionSignal > 0.01f)
            {
                InjectToChannel(simulator, graph, SensoryChannel.VisualMotion, motionSignal * MAX_SENSORY_CURRENT * 0.5f * motionGain);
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

                float dist = pawn.Position.DistanceTo(bestFood.Position);
                float activation = 1.0f - (dist / MAX_FOOD_DISTANCE);
                activation = Math.Max(0f, Math.Min(1f, activation));

                // Hunger amplifies food scent sensitivity
                float hungerMultiplier = 1f + 2f * Hunger;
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
            float smoke = 0f;
            List<Thing> fires = pawn.Map.listerThings.ThingsOfDef(ThingDefOf.Fire);
            for (int i = 0; i < fires.Count; i++)
            {
                float dist = pawn.Position.DistanceTo(fires[i].Position);
                if (dist < 15f)
                {
                    smoke += (1.0f - dist / 15f) * 0.3f;
                    if (dist < 4f)
                        SenseDanger(pawn, 1f - dist / 4f, fires[i]);
                }
            }

            if (smoke > 0.01f)
            {
                InjectToChannel(simulator, graph, SensoryChannel.OlfactoryDanger,
                    Math.Min(smoke, 1f) * MAX_SENSORY_CURRENT * 0.6f * dangerGain);
            }
        }

        private void EncodeTemperature(Pawn pawn, LIFSimulator simulator, ConnectomeGraph graph)
        {
            Temperature = new ThermalSense(pawn);
            if (Temperature.Pressure <= 0f)
                return;

            InjectToChannel(simulator, graph, SensoryChannel.Thermosensory,
                MAX_SENSORY_CURRENT * 0.4f * Temperature.Pressure);
            InjectToChannel(simulator, graph, Temperature.TooHot ? SensoryChannel.Heat : SensoryChannel.Cold,
                MAX_SENSORY_CURRENT * MathF.Sqrt(Temperature.Pressure));

            ThermalTarget = Temperature.FindTarget(pawn);
            if (!ThermalTarget.IsValid)
                return;

            ThermalBearing = MathF.Atan2(ThermalTarget.z - pawn.Position.z, ThermalTarget.x - pawn.Position.x);
            // Use the strongest alarm for the shared escape input and direction.
            if (Temperature.Alarm > dangerSignal)
            {
                ThermalEscape = true;
                SenseDanger(pawn, Temperature.Alarm, null, ThermalBearing);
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
                InjectToChannel(simulator, graph, SensoryChannel.Mechanosensory,
                    weatherSignal * MAX_SENSORY_CURRENT * 0.3f);
            }
        }

        private void EncodeInjury(Pawn pawn, LIFSimulator simulator, ConnectomeGraph graph)
        {
            // Chronic pain sustains nociception but has no direction. Only a
            // recent hit contributes a temporary alarm and a source to avoid.
            InjectToChannel(simulator, graph, SensoryChannel.Nociceptor,
                MAX_SENSORY_CURRENT * Math.Min(2f, pain + 1.5f * injury));
            if (injury <= 0f)
                return;

            SenseDanger(pawn, injury, injurySource, impactHeading);
            injury *= DAMAGE_DECAY;
            if (injury < 0.05f)
            {
                injury = 0f;
                injurySource = null;
                impactHeading = null;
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
