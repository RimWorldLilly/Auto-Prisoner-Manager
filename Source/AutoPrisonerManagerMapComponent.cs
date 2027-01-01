using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace AutoPrisonerManager;

public sealed class AutoPrisonerManagerMapComponent : MapComponent
{

    private int nextCheckTick;
    private Dictionary<string, int> lastTradeAttemptByTrader = new();

    public AutoPrisonerManagerMapComponent(Map map) : base(map)
    {
    }

    public override void MapComponentTick()
    {
        base.MapComponentTick();

        if (!map.IsPlayerHome || Current.ProgramState != ProgramState.Playing)
        {
            return;
        }

        int now = Find.TickManager.TicksGame;
        if (now < nextCheckTick)
        {
            return;
        }

        nextCheckTick = now + AutoPrisonerManagerMod.Settings.CheckIntervalTicks;

        if (AutoPrisonerManagerMod.Settings.EnableGoodwillRelease)
        {
            UpdateGoodwillReleaseTreatments();
        }

        if (AutoPrisonerManagerMod.Settings.EnableAutoSeller && AutoSellerIntegration.IsAvailable)
        {
            TryAutomaticSale(now);
        }

        RemoveExpiredTradeAttempts(now);
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Collections.Look(
            ref lastTradeAttemptByTrader,
            "lastTradeAttemptByTrader",
            LookMode.Value,
            LookMode.Value);

        if (Scribe.mode == LoadSaveMode.PostLoadInit && lastTradeAttemptByTrader == null)
        {
            lastTradeAttemptByTrader = new Dictionary<string, int>();
        }
    }

    private void UpdateGoodwillReleaseTreatments()
    {
        List<Pawn> prisoners = map.mapPawns.AllPawns
            .Where(pawn =>
                pawn != null &&
                pawn.Spawned &&
                pawn.IsPrisonerOfColony &&
                pawn.guest != null &&
                pawn.Faction != null)
            .ToList();

        foreach (IGrouping<Faction, Pawn> factionGroup in prisoners.GroupBy(pawn => pawn.Faction))
        {
            // Wait for the current release to leave the map and apply its goodwill before choosing another.
            if (factionGroup.Any(AutoPrisonerManagerLogic.IsWaitingForGoodwillRelease))
            {
                continue;
            }

            Pawn? bestCandidate = factionGroup
                .Where(pawn => AutoPrisonerManagerLogic.ShouldPrioritizeRelease(pawn))
                .OrderByDescending(AutoPrisonerManagerLogic.PotentialGoodwillGain)
                .FirstOrDefault();

            if (bestCandidate == null ||
                bestCandidate.guest == null ||
                bestCandidate.guest.ExclusiveInteractionMode == PrisonerInteractionModeDefOf.Release)
            {
                continue;
            }

            bestCandidate.guest.SetExclusiveInteraction(PrisonerInteractionModeDefOf.Release);

            Log.Message(
                "[Auto Prisoner Manager] Changed prisoner treatment to Release: " +
                bestCandidate.LabelShort +
                " (" +
                factionGroup.Key.Name +
                ", expected goodwill +" +
                AutoPrisonerManagerLogic.PotentialGoodwillGain(bestCandidate) +
                ").");
        }
    }

    private void TryAutomaticSale(int now)
    {
        bool hasPrisonerForSale = map.mapPawns.AllPawns.Any(pawn =>
            pawn != null &&
            pawn.Spawned &&
            pawn.IsPrisonerOfColony &&
            pawn.guest != null &&
            pawn.guest.ExclusiveInteractionMode != PrisonerInteractionModeDefOf.Release &&
            !AutoPrisonerManagerLogic.ShouldPrioritizeRelease(pawn));

        if (!hasPrisonerForSale)
        {
            return;
        }

        if (!AutoSellerIntegration.TryGetMapContext(
                map,
                out int ruleCount,
                out bool autoSellerAiEnabled,
                out Pawn? preferredNegotiator) ||
            ruleCount <= 0)
        {
            return;
        }

        // When Auto Seller's own AI is active, its WorkGiver/JobDriver handles the same configured rules.
        if (autoSellerAiEnabled || IsTradeWindowOpen())
        {
            return;
        }

        Pawn? negotiator = IsValidNegotiator(preferredNegotiator)
            ? preferredNegotiator
            : FindNegotiator();

        if (negotiator == null)
        {
            return;
        }

        if (map.passingShipManager?.passingShips != null)
        {
            foreach (PassingShip ship in map.passingShipManager.passingShips.ToList())
            {
                ITrader? trader = ship as ITrader;
                if (trader == null ||
                    ship.Faction == null ||
                    trader.TradeCurrency != TradeCurrency.Silver ||
                    !negotiator.CanTradeWith(ship.Faction, trader.TraderKind))
                {
                    continue;
                }

                string key = "ship:" + trader.TraderName;
                if (WasAttemptedRecently(key, now))
                {
                    continue;
                }

                TryTradeOnce(trader, key, negotiator, now);
                return;
            }
        }

        foreach (Thing thing in map.listerThings.AllThings.ToList())
        {
            if (thing is not ITrader trader ||
                thing.Faction == null ||
                thing.Faction == Faction.OfPlayer ||
                trader.TradeCurrency != TradeCurrency.Silver ||
                !trader.CanTradeNow ||
                !negotiator.CanTradeWith(thing.Faction, trader.TraderKind))
            {
                continue;
            }

            string key = "thing:" + thing.ThingID;
            if (WasAttemptedRecently(key, now))
            {
                continue;
            }

            TryTradeOnce(trader, key, negotiator, now);
            return;
        }
    }

    private void TryTradeOnce(
        ITrader trader,
        string key,
        Pawn negotiator,
        int now)
    {
        lastTradeAttemptByTrader[key] = now;

        bool traded = AutoSellerIntegration.TryExecuteTrade(trader, negotiator);
        if (traded)
        {
            Log.Message(
                "[Auto Prisoner Manager] Auto Seller trade completed with " +
                trader.TraderName +
                " while non-goodwill prisoners were held.");
        }
    }

    private bool WasAttemptedRecently(string key, int now)
    {
        return lastTradeAttemptByTrader.TryGetValue(key, out int lastTick) &&
               now - lastTick < AutoPrisonerManagerMod.Settings.TraderRetryDelayTicks;
    }

    private void RemoveExpiredTradeAttempts(int now)
    {
        foreach (string key in lastTradeAttemptByTrader
                     .Where(pair => now - pair.Value >= AutoPrisonerManagerMod.Settings.TraderRetryDelayTicks)
                     .Select(pair => pair.Key)
                     .ToList())
        {
            lastTradeAttemptByTrader.Remove(key);
        }
    }

    private Pawn? FindNegotiator()
    {
        return map.mapPawns.FreeColonists
            .Where(IsValidNegotiator)
            .OrderByDescending(pawn => pawn.GetStatValue(StatDefOf.TradePriceImprovement))
            .FirstOrDefault();
    }

    private bool IsValidNegotiator(Pawn? pawn)
    {
        return pawn != null &&
               pawn.Spawned &&
               pawn.Map == map &&
               pawn.Faction == Faction.OfPlayer &&
               !pawn.Dead &&
               !pawn.Downed &&
               !pawn.InMentalState;
    }

    private static bool IsTradeWindowOpen()
    {
        try
        {
            object windowStack = Find.WindowStack;
            Type type = windowStack.GetType();

            object? windows =
                AccessTools.Property(type, "Windows")?.GetValue(windowStack) ??
                AccessTools.Field(type, "windows")?.GetValue(windowStack);

            if (windows is not System.Collections.IEnumerable enumerable)
            {
                return false;
            }

            foreach (object? window in enumerable)
            {
                string? name = window?.GetType().FullName;
                if (name != null &&
                    (name.Contains("Dialog_Trade", StringComparison.Ordinal) ||
                     name.Contains("Window_DynamicTrade", StringComparison.Ordinal)))
                {
                    return true;
                }
            }
        }
        catch
        {
            // A missing WindowStack enumeration must not prevent prisoner processing.
        }

        return false;
    }
}
