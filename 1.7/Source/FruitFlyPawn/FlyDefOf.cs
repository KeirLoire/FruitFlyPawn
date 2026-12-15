using RimWorld;
using Verse;

namespace FruitFlyPawn
{
    [DefOf]
    public static class FlyDefOf
    {
        public static ThingDef FruitFly_Connectome;
        public static PawnKindDef FruitFly_ConnectomeKind;
        public static JobDef FlyIdle;
        public static JobDef FlyMove;
        public static JobDef FlySettle;
        public static JobDef FlyFlee;
        public static JobDef FlyForage;
        public static JobDef FlyAttack;
        public static JobDef FlyRest;

        static FlyDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(FlyDefOf));
        }
    }
}
