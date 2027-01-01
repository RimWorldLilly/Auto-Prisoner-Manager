using System.Reflection;
using System.Collections;
using HarmonyLib;
using RimWorld;
using Verse;

namespace AutoPrisonerManager;

internal static class AutoSellerIntegration
{
    private const string AutoSellerAssemblyName = "RWAutoSell";
    private const string AutoSellerTradeTypeName = "RWAutoSell.ASTrade";
    private const string AutoSellerMapCompTypeName = "RWAutoSell.ASMapComp";

    private static MethodInfo? createTradeMethod;
    private static bool missingTradeMethodLogged;

    public static bool IsAvailable { get; private set; }

    public static void Install(Harmony harmony)
    {
        // Auto Seller is optional. Its absence must not affect goodwill release or mod startup.
        Assembly? autoSellerAssembly = AppDomain.CurrentDomain
            .GetAssemblies()
            .FirstOrDefault(assembly => assembly.GetName().Name == AutoSellerAssemblyName);

        if (autoSellerAssembly == null)
        {
            return;
        }

        try
        {
            Type? tradeType = autoSellerAssembly.GetType(AutoSellerTradeTypeName);
            MethodInfo? setTradables = tradeType?
                .GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                .FirstOrDefault(method =>
                {
                    if (method.Name != "SetTradables") return false;
                    ParameterInfo[] parameters = method.GetParameters();
                    return parameters.Length > 0 && parameters[0].ParameterType == typeof(List<Tradeable>);
                });

            if (setTradables == null)
            {
                Log.Warning("[Auto Prisoner Manager] Auto Seller was detected, but ASTrade.SetTradables was not found; prisoner sale integration is disabled.");
                return;
            }

            MethodInfo? postfix = AccessTools.Method(typeof(AutoSellerIntegration), nameof(SetTradablesPostfix));
            if (postfix == null)
            {
                Log.Warning("[Auto Prisoner Manager] Could not resolve the Auto Seller integration patch; prisoner sale integration is disabled.");
                return;
            }

            harmony.Patch(setTradables, postfix: new HarmonyMethod(postfix));
            IsAvailable = true;
        }
        catch (Exception exception)
        {
            IsAvailable = false;
            Log.ErrorOnce("[Auto Prisoner Manager] Auto Seller integration could not be initialized. Goodwill release remains available: " + exception, 17382046);
            return;
        }

        try
        {
            Type? tradeType = autoSellerAssembly.GetType(AutoSellerTradeTypeName);
            createTradeMethod = tradeType?
                .GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                .FirstOrDefault(method =>
                {
                    if (method.Name != "CreateTrade") return false;
                    ParameterInfo[] parameters = method.GetParameters();
                    return parameters.Length == 3 &&
                           parameters[0].ParameterType == typeof(ITrader) &&
                           parameters[1].ParameterType == typeof(Pawn) &&
                           parameters[2].ParameterType == typeof(bool);
                });

            if (createTradeMethod == null)
            {
                missingTradeMethodLogged = true;
                Log.Warning("[Auto Prisoner Manager] Auto Seller ASTrade.CreateTrade signature was not found; direct fallback trading is unavailable. Auto Seller's own AI may still handle configured rules.");
            }
        }
        catch (Exception exception)
        {
            createTradeMethod = null;
            missingTradeMethodLogged = true;
            Log.Warning("[Auto Prisoner Manager] Could not initialize Auto Seller's direct trade fallback: " + exception);
        }
    }

    public static bool TryGetMapContext(
        Map map,
        out int ruleCount,
        out bool autoSellerAiEnabled,
        out Pawn? preferredNegotiator)
    {
        ruleCount = 0;
        autoSellerAiEnabled = false;
        preferredNegotiator = null;

        try
        {
            Assembly? autoSellerAssembly = AppDomain.CurrentDomain
                .GetAssemblies()
                .FirstOrDefault(assembly => assembly.GetName().Name == AutoSellerAssemblyName);
            Type? mapCompType = autoSellerAssembly?.GetType(AutoSellerMapCompTypeName);
            if (mapCompType == null) return false;

            MethodInfo? getSingleton = AccessTools.Method(mapCompType, "GetSingleton", new[] { typeof(Map) });
            if (getSingleton == null) return false;

            object? mapComp = getSingleton.Invoke(null, new object[] { map });
            if (mapComp == null) return false;

            PropertyInfo? rulesProperty = AccessTools.Property(mapCompType, "Rules");
            ruleCount = GetCollectionCount(rulesProperty?.GetValue(mapComp));

            PropertyInfo? settingsProperty = AccessTools.Property(mapCompType, "MSettings");
            object? mapSettings = settingsProperty?.GetValue(mapComp);
            if (mapSettings != null)
            {
                FieldInfo? aiField = AccessTools.Field(mapSettings.GetType(), "ASAITog");
                if (aiField?.GetValue(mapSettings) is bool enabled) autoSellerAiEnabled = enabled;
            }

            FieldInfo? negotiatorField = AccessTools.Field(mapCompType, "Negogiator");
            preferredNegotiator = negotiatorField?.GetValue(mapComp) as Pawn;
            return true;
        }
        catch (Exception exception)
        {
            Log.ErrorOnce("[Auto Prisoner Manager] Failed to read Auto Seller's map context; skipping only the optional sale attempt: " + exception, 17382044);
            return false;
        }
    }

    public static bool TryExecuteTrade(ITrader trader, Pawn negotiator)
    {
        if (createTradeMethod == null)
        {
            if (!missingTradeMethodLogged)
            {
                missingTradeMethodLogged = true;
                Log.Warning("[Auto Prisoner Manager] Auto Seller's internal trade method is unavailable; skipping automatic sale.");
            }

            return false;
        }

        try
        {
            return createTradeMethod.Invoke(
                null,
                new object[] { trader, negotiator, false }) is bool traded && traded;
        }
        catch (Exception exception)
        {
            Log.ErrorOnce(
                "[Auto Prisoner Manager] Auto Seller trade invocation failed: " + exception,
                17382043);
            return false;
        }
    }

    private static int GetCollectionCount(object? value)
    {
        if (value is ICollection collection)
        {
            return collection.Count;
        }

        if (value is IEnumerable enumerable)
        {
            int count = 0;
            foreach (object? _ in enumerable)
            {
                count++;
            }

            return count;
        }

        return 0;
    }

    private static void SetTradablesPostfix(List<Tradeable> __0)
    {
        try
        {
            if (__0 == null || __0.Count == 0) return;
            bool changed = false;
            foreach (Tradeable? tradeable in __0)
            {
                if (tradeable == null) continue;
                Pawn? prisoner = tradeable.AnyThing as Pawn;
                if (prisoner == null || !prisoner.IsPrisonerOfColony || tradeable.CountToTransfer >= 0) continue;

                // The setting controls prisoner selling through both Auto Seller's AI and the direct fallback.
                if (!AutoPrisonerManagerMod.Settings.EnableAutoSeller ||
                    AutoPrisonerManagerLogic.ShouldProtectFromAutoSale(prisoner))
                {
                    tradeable.AdjustTo(0);
                    changed = true;
                }
            }
            if (changed) TradeSession.deal.UpdateCurrencyCount();
        }
        catch (Exception exception)
        {
            Log.ErrorOnce("[Auto Prisoner Manager] Auto Seller's trade-list patch failed; prisoner management will continue: " + exception, 17382045);
        }
    }
}
