using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AutoPrisonerManager;

internal static class AutoPrisonerManagerLogic
{
    private static bool settlementAttackLookupWarned;

    public static int PotentialGoodwillGain(Pawn prisoner)
    {
        if (prisoner == null ||
            !prisoner.IsPrisonerOfColony ||
            prisoner.guest == null ||
            prisoner.Faction == null ||
            prisoner.HostFaction != Faction.OfPlayer)
        {
            return 0;
        }

        Faction originalFaction = prisoner.Faction;
        Faction playerFaction = Faction.OfPlayer;
        if (playerFaction == null || !CanFactionGainGoodwill(originalFaction, playerFaction))
        {
            return 0;
        }

        int gain = 0;
        if (!prisoner.InMentalState &&
            prisoner.health != null &&
            prisoner.health.hediffSet.BleedRateTotal < AutoPrisonerManagerMod.Settings.HealthyBleedRateLimit)
        {
            gain += AutoPrisonerManagerMod.Settings.HealthyPrisonerGoodwillGain;
            if (PawnUtility.IsFactionLeader(prisoner))
            {
                gain += AutoPrisonerManagerMod.Settings.FactionLeaderGoodwillBonus;
            }
        }

        int tended = prisoner.mindState?.timesGuestTendedToByPlayer ?? 0;
        gain += Math.Clamp(tended, 0, AutoPrisonerManagerMod.Settings.MaxTendedGoodwillGain);

        if (gain <= 0)
        {
            return 0;
        }

        int currentGoodwill = originalFaction.GoodwillWith(playerFaction);
        return Math.Min(gain, Math.Max(0, 100 - currentGoodwill));
    }

    public static bool ShouldPrioritizeRelease(Pawn prisoner)
    {
        return AutoPrisonerManagerMod.Settings.EnableGoodwillRelease &&
               PotentialGoodwillGain(prisoner) > 0;
    }

    public static bool ShouldProtectFromAutoSale(Pawn prisoner)
    {
        if (prisoner?.guest == null)
        {
            return false;
        }

        return prisoner.guest.ExclusiveInteractionMode == PrisonerInteractionModeDefOf.Release ||
               ShouldPrioritizeRelease(prisoner);
    }

    public static bool IsWaitingForGoodwillRelease(Pawn prisoner)
    {
        return prisoner?.guest != null &&
               prisoner.guest.ExclusiveInteractionMode == PrisonerInteractionModeDefOf.Release &&
               PotentialGoodwillGain(prisoner) > 0;
    }

    private static bool CanFactionGainGoodwill(Faction originalFaction, Faction playerFaction)
    {
        if (originalFaction.def.hidden ||
            playerFaction.def.hidden ||
            originalFaction.def.permanentEnemy ||
            playerFaction.def.permanentEnemy ||
            originalFaction.defeated ||
            playerFaction.defeated ||
            originalFaction == playerFaction)
        {
            return false;
        }

        // Mirrors Faction.TryAffectGoodwillWith's positive-goodwill restrictions.
        if (originalFaction.IsPlayer && IsPlayerAttackingSettlementOf(playerFaction))
        {
            return false;
        }

        if (playerFaction.IsPlayer && IsPlayerAttackingSettlementOf(originalFaction))
        {
            return false;
        }

        return originalFaction.GoodwillWith(playerFaction) < 100;
    }

    private static bool IsPlayerAttackingSettlementOf(Faction faction)
    {
        try
        {
            Assembly gameAssembly = typeof(Faction).Assembly;
            Type? utilityType =
                gameAssembly.GetType("RimWorld.Planet.SettlementUtility") ??
                gameAssembly.GetType("RimWorld.SettlementUtility");

            MethodInfo? method = utilityType == null
                ? null
                : AccessTools.Method(
                    utilityType,
                    "IsPlayerAttackingAnySettlementOf",
                    new[] { typeof(Faction) });

            if (method == null)
            {
                if (!settlementAttackLookupWarned)
                {
                    settlementAttackLookupWarned = true;
                    Log.Warning("[Auto Prisoner Manager] Could not find SettlementUtility.IsPlayerAttackingAnySettlementOf; settlement-attack goodwill restriction could not be checked.");
                }

                return true;
            }

            return method.Invoke(null, new object[] { faction }) is bool result && result;
        }
        catch (Exception exception)
        {
            Log.ErrorOnce(
                "[Auto Prisoner Manager] Failed to check settlement-attack goodwill restriction; goodwill release is being skipped: " + exception,
                17382041);
            return true;
        }
    }
}
