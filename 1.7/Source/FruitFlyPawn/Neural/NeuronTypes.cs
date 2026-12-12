namespace FruitFlyPawn.Neural
{
    public enum NeuronType : byte
    {
        Sensory = 0,
        Interneuron = 1,
        Motor = 2
    }

    public enum Neurotransmitter : byte
    {
        Acetylcholine = 0,  // Excitatory
        GABA = 1,           // Inhibitory
        Glutamate = 2,      // Can be excitatory or inhibitory
        Dopamine = 3,       // Modulatory (reward/learning)
        Serotonin = 4,
        Histamine = 5,
        Octopamine = 6,
        Unknown = 7
    }

    /// <summary>
    /// Sensory input channels mapped to specific neuron groups.
    /// Each channel corresponds to a biological sensory modality in Drosophila.
    /// </summary>
    public enum SensoryChannel : byte
    {
        VisualLooming = 0,      // LC4/LPLC2 looming detectors - threat proximity
        VisualMotion = 1,       // T4/T5 motion detectors - movement detection
        OlfactoryFood = 2,      // ORN→PN food odor pathway
        OlfactoryDanger = 3,    // ORN→PN danger/predator odor
        Thermosensory = 4,      // Temperature sensing
        Mechanosensory = 5,     // Touch/vibration
        Nociceptor = 6,         // Pain/damage
        Thirst = 7,             // Optional Dubs Bad Hygiene inputs
        Bladder = 8,
        AmbientLight = 9,       // Brightness at the pawn
        LightContrast = 10,     // Positive brightness difference nearby
        SleepPressure = 11,     // Fatigue, amplified by darkness
        Heat = 12,              // Above the pawn's comfort range
        Cold = 13,              // Below the pawn's comfort range
        Hunger = 14,
        Comfort = 15,
        Beauty = 16,
        Indoors = 17,
        Outdoors = 18
    }

    /// <summary>
    /// Game actions read from groups of neurons. The action mapping is a modeling choice.
    /// </summary>
    public enum MotorChannel : byte
    {
        ForwardWalk = 0,
        TurnLeft = 1,
        TurnRight = 2,
        GiantFiber = 3,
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

    public static class NeuralConstants
    {
        // LIF neuron parameters
        public const float TAU = 20f;              // Membrane time constant (ms)
        public const float V_REST = -65f;           // Resting potential (mV)
        public const float V_THRESHOLD = -50f;      // Spike threshold (mV)
        public const float V_RESET = -70f;          // Post-spike reset potential (mV)
        public const float DT = 1f;                 // Integration timestep (ms)
        public const float REFRACTORY_PERIOD = 2f;  // Absolute refractory period (ms)

        // Synaptic parameters
        public const float EXCITATORY_WEIGHT_SCALE = 0.5f;  // Scale factor for ACh/Glutamate synapses
        public const float INHIBITORY_WEIGHT_SCALE = -1.0f; // Scale factor for GABA synapses
        public const float DOPAMINE_MODULATION = 0.1f;      // Dopamine learning rate

        // Simulation configuration
        public const int DEFAULT_STEPS_PER_TICK = 5;    // LIF steps per game tick
        public const int DEFAULT_TICKS_PER_DECISION = 10; // Game ticks between brain updates
        public const int DEFAULT_NEURON_COUNT = 668;     // DesktopFly subcircuit size

        // Spike rate thresholds for motor decoding
        public const float MOTOR_ACTIVATION_THRESHOLD = 0.3f;   // Min spike rate to trigger action
        public const float EMERGENCY_THRESHOLD = 0.8f;           // Giant Fiber emergency threshold
    }
}
