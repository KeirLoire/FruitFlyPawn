using System.Reflection;
using Verse;

namespace FruitFlyPawn
{
    public class FruitFlyPawnMod : Mod
    {
        public FruitFlyPawnMod(ModContentPack content) : base(content)
        {
            var harmony = new HarmonyLib.Harmony("keirloire.fruitflypawn");
            harmony.PatchAll(Assembly.GetExecutingAssembly());
            Log.Message("[FruitFlyPawn] Mod initialized. Connectome neural simulation active.");
        }
    }
}
