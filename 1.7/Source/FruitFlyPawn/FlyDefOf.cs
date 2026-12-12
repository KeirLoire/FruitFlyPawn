using RimWorld;
using Verse;

namespace FruitFlyPawn
{
    [DefOf]
    public static class FlyDefOf
    {
        public static ThingDef FruitFly_Connectome;
        public static PawnKindDef FruitFly_ConnectomeKind;
        public static JobDef FlyMove;
        public static JobDef FlyFlee;
        public static JobDef FlyForage;
        public static JobDef FlyAttack;
        public static JobDef FlyRest;
        public static NeedDef FlyStamina;

        static FlyDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(FlyDefOf));
        }
    }
}
