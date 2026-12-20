using HarmonyLib;
using HautsFramework;
using RimWorld;
using RimWorld.Planet;
using System.Reflection;
using Verse;

namespace HautsPsycasts
{
    [StaticConstructorOnStartup]
    public class HautsPsycasts
    {
        private static readonly Type patchType = typeof(HautsPsycasts);
        static HautsPsycasts()
        {
            Harmony harmony = new Harmony(id: "rimworld.hautarche.hautspsycasts");
            harmony.Patch(AccessTools.Method(typeof(Caravan), nameof(Caravan.GetGizmos)),
                          postfix: new HarmonyMethod(patchType, nameof(HVPGetGizmosPostfix)));
            harmony.Patch(AccessTools.Method(typeof(WorldComponent_HautsDelayedResurrections), nameof(WorldComponent_HautsDelayedResurrections.PreResurrectionModdedCorpseInteractions)),
                          postfix: new HarmonyMethod(patchType, nameof(HVPPreResurrectionModdedCorpseInteractionsPostfix)));
            harmony.Patch(AccessTools.Method(typeof(ThingSetMaker), nameof(ThingSetMaker.Generate), new[] { typeof(ThingSetMakerParams) }),
                          postfix: new HarmonyMethod(patchType, nameof(HVP_ThingSetMaker_GeneratePostfix)));
            harmony.Patch(AccessTools.Method(typeof(Hediff_Psylink), nameof(Hediff_Psylink.TryGiveAbilityOfLevel)),
                          postfix: new HarmonyMethod(patchType, nameof(HVP_TryGiveAbilityOfLevelPostfix)));
            Log.Message("HVP_Initialize".Translate().CapitalizeFirst());
        }
        internal static object GetInstanceField(Type type, object instance, string fieldName)
        {
            BindingFlags bindFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
                | BindingFlags.Static;
            FieldInfo field = type.GetField(fieldName, bindFlags);
            return field.GetValue(instance);
        }
        //adds the "retrieve everything" button(s) for any of the caravan members' Vault Skips to its gizmos
        public static IEnumerable<Gizmo> HVPGetGizmosPostfix(IEnumerable<Gizmo> __result, Caravan __instance)
        {
            foreach (Gizmo gizmo in __result)
            {
                yield return gizmo;
            }
            foreach (Pawn p in __instance.PawnsListForReading)
            {
                p.health.hediffSet.TryGetHediff(HVPDefOf.HVP_Hammerspace, out Hediff hediff);
                if (hediff != null)
                {
                    HediffComp_Hammerspace hchs = hediff.TryGetComp<HediffComp_Hammerspace>();
                    if (hchs != null)
                    {
                        foreach (Gizmo giz2 in hchs.CompGetGizmos())
                        {
                            yield return giz2;
                        }
                    }
                }
            }
        }
        //jettison corpses that are undergoing delayed resurrection from a vault skip in a caravan into the caravan's inventory, as otherwise the pawn will immediately disappear from the caravan upon resurrecting
        public static void HVPPreResurrectionModdedCorpseInteractionsPostfix(Corpse corpse)
        {
            foreach (Caravan c in Find.WorldObjects.Caravans)
            {
                foreach (Pawn p in c.PawnsListForReading)
                {
                    p.health.hediffSet.TryGetHediff(HVPDefOf.HVP_Hammerspace, out Hediff hediff);
                    if (hediff != null)
                    {
                        HediffComp_Hammerspace hchs = hediff.TryGetComp<HediffComp_Hammerspace>();
                        if (hchs != null)
                        {
                            foreach (Thing t in hchs.innerContainer)
                            {
                                if (t == corpse)
                                {
                                    hchs.innerContainer.TryTransferToContainer(corpse, hchs.Pawn.inventory.innerContainer, corpse.stackCount, out Thing thing);
                                    return;
                                }
                            }
                        }
                    }
                }
            }
        }
        //handles the mod setting for selling extra psytrainers
        public static void HVP_ThingSetMaker_GeneratePostfix(ref List<Thing> __result, ThingSetMakerParams parms)
        {
            if (parms.traderDef != null && parms.traderDef.stockGenerators != null)
            {
                int numPsytrainers = 0;
                List<ThingDef> generatedDefs = new List<ThingDef>();
                foreach (Thing t in __result)
                {
                    if (t.def.thingCategories != null && t.def.thingCategories.Contains(ThingCategoryDefOf.NeurotrainersPsycast))
                    {
                        numPsytrainers++;
                        generatedDefs.Add(t.def);
                    }
                }
                numPsytrainers *= (int)HVP_Mod.settings.psytrainersForSaleMultiplier - 1;
                if (numPsytrainers > 0)
                {
                    IEnumerable<ThingDef> descendantThingDefs = ThingCategoryDefOf.NeurotrainersPsycast.DescendantThingDefs;
                    while (numPsytrainers > 0)
                    {
                        ThingDef chosenThingDef;
                        if (!descendantThingDefs.Where((ThingDef t) => t.tradeability.TraderCanSell() && !generatedDefs.Contains(t)).TryRandomElement(out chosenThingDef))
                        {
                            break;
                        }
                        Thing toAdd = StockGeneratorUtility.TryMakeForStock(chosenThingDef, 1, parms.makingFaction).FirstOrDefault();
                        if (toAdd != null)
                        {
                            __result.Add(toAdd);
                            generatedDefs.Add(toAdd.def);
                        }
                        numPsytrainers--;
                    }
                }
            }
        }
        //handles the mod setting for gaining extra random level-appropriate psycasts on gaining a new psylink level. Only works up to level 6 to prevent you from getting extra level 7+ psycasts with Cooler Psycasts
        public static void HVP_TryGiveAbilityOfLevelPostfix(Hediff_Psylink __instance, int abilityLevel)
        {
            if (abilityLevel <= 6)
            {
                int psycastsToAward = (int)HVP_Mod.settings.psycastsLearnedPerLevel - 1;
                if (psycastsToAward > 0 && __instance.pawn.abilities != null)
                {
                    HVPUtility.LearnBonusPsycast(__instance, abilityLevel, psycastsToAward);
                }
            }
        }
    }
}
