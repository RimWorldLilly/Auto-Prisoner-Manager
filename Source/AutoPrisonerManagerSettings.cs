using UnityEngine;
using Verse;

namespace AutoPrisonerManager;

public sealed class AutoPrisonerManagerSettings : ModSettings
{
    public bool EnableGoodwillRelease = true;
    public bool EnableAutoSeller = true;

    public int CheckIntervalTicks = 250;
    public int TraderRetryDelayTicks = 60000;
    public float HealthyBleedRateLimit = 0.001f;
    public int HealthyPrisonerGoodwillGain = 12;
    public int FactionLeaderGoodwillBonus = 40;
    public int MaxTendedGoodwillGain = 10;

    private string checkIntervalBuffer = string.Empty;
    private string traderRetryDelayBuffer = string.Empty;
    private string healthyBleedRateBuffer = string.Empty;
    private string healthyGoodwillBuffer = string.Empty;
    private string factionLeaderBonusBuffer = string.Empty;
    private string tendedGoodwillBuffer = string.Empty;

    public override void ExposeData()
    {
        Scribe_Values.Look(ref EnableGoodwillRelease, "enableGoodwillRelease", true);
        Scribe_Values.Look(ref EnableAutoSeller, "enableAutoSeller", true);
        Scribe_Values.Look(ref CheckIntervalTicks, "checkIntervalTicks", 250);
        Scribe_Values.Look(ref TraderRetryDelayTicks, "traderRetryDelayTicks", 60000);
        Scribe_Values.Look(ref HealthyBleedRateLimit, "healthyBleedRateLimit", 0.001f);
        Scribe_Values.Look(ref HealthyPrisonerGoodwillGain, "healthyPrisonerGoodwillGain", 12);
        Scribe_Values.Look(ref FactionLeaderGoodwillBonus, "factionLeaderGoodwillBonus", 40);
        Scribe_Values.Look(ref MaxTendedGoodwillGain, "maxTendedGoodwillGain", 10);

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            CheckIntervalTicks = Mathf.Clamp(CheckIntervalTicks, 1, 60000);
            TraderRetryDelayTicks = Mathf.Clamp(TraderRetryDelayTicks, 1, 600000);
            HealthyBleedRateLimit = Mathf.Clamp(HealthyBleedRateLimit, 0f, 0.1f);
            HealthyPrisonerGoodwillGain = Mathf.Clamp(HealthyPrisonerGoodwillGain, 0, 100);
            FactionLeaderGoodwillBonus = Mathf.Clamp(FactionLeaderGoodwillBonus, 0, 100);
            MaxTendedGoodwillGain = Mathf.Clamp(MaxTendedGoodwillGain, 0, 100);
        }

        base.ExposeData();
    }

    public void Draw(Rect inRect)
    {
        Listing_Standard listing = new();
        listing.Begin(inRect);

        listing.CheckboxLabeled(
            "APM_EnableGoodwillRelease".Translate(),
            ref EnableGoodwillRelease);

        listing.GapLine();

        if (AutoSellerIntegration.IsAvailable)
        {
            listing.CheckboxLabeled(
                "APM_EnableAutoSeller".Translate(),
                ref EnableAutoSeller);
        }
        else
        {
            listing.Label("APM_AutoSellerUnavailable".Translate());
        }

        listing.GapLine();
        listing.Label("APM_TimingSettings".Translate());
        DrawIntSetting(listing, "APM_CheckInterval".Translate(CheckIntervalTicks),
            ref CheckIntervalTicks, ref checkIntervalBuffer, 1, 60000);
        DrawIntSetting(listing, "APM_TraderRetryDelay".Translate(TraderRetryDelayTicks),
            ref TraderRetryDelayTicks, ref traderRetryDelayBuffer, 1, 600000);

        listing.GapLine();
        listing.Label("APM_GoodwillSettings".Translate());
        DrawFloatSetting(listing, "APM_HealthyBleedRateLimit".Translate(HealthyBleedRateLimit),
            ref HealthyBleedRateLimit, ref healthyBleedRateBuffer, 0f, 0.1f);
        DrawIntSetting(listing, "APM_HealthyPrisonerGoodwillGain".Translate(HealthyPrisonerGoodwillGain),
            ref HealthyPrisonerGoodwillGain, ref healthyGoodwillBuffer, 0, 100);
        DrawIntSetting(listing, "APM_FactionLeaderGoodwillBonus".Translate(FactionLeaderGoodwillBonus),
            ref FactionLeaderGoodwillBonus, ref factionLeaderBonusBuffer, 0, 100);
        DrawIntSetting(listing, "APM_MaxTendedGoodwillGain".Translate(MaxTendedGoodwillGain),
            ref MaxTendedGoodwillGain, ref tendedGoodwillBuffer, 0, 100);

        listing.Gap(12f);
        listing.Label("APM_SettingsExplanation".Translate());

        listing.End();
    }

    private static void DrawIntSetting(
        Listing_Standard listing,
        string label,
        ref int value,
        ref string buffer,
        int minimum,
        int maximum)
    {
        listing.Label(label);
        Rect row = listing.GetRect(30f);
        const float inputWidth = 90f;
        const float gap = 8f;
        Rect sliderRect = new(row.x, row.y, row.width - inputWidth - gap, row.height);
        Rect inputRect = new(row.xMax - inputWidth, row.y, inputWidth, row.height);

        int previous = value;
        value = Mathf.RoundToInt(Widgets.HorizontalSlider(sliderRect, value, minimum, maximum, roundTo: 1f));
        if (value != previous)
            buffer = value.ToString();

        if (string.IsNullOrEmpty(buffer))
            buffer = value.ToString();

        Widgets.TextFieldNumeric<int>(inputRect, ref value, ref buffer, minimum, maximum);
        value = Mathf.Clamp(value, minimum, maximum);
    }

    private static void DrawFloatSetting(
        Listing_Standard listing,
        string label,
        ref float value,
        ref string buffer,
        float minimum,
        float maximum)
    {
        listing.Label(label);
        Rect row = listing.GetRect(30f);
        const float inputWidth = 90f;
        const float gap = 8f;
        Rect sliderRect = new(row.x, row.y, row.width - inputWidth - gap, row.height);
        Rect inputRect = new(row.xMax - inputWidth, row.y, inputWidth, row.height);

        float previous = value;
        value = Widgets.HorizontalSlider(sliderRect, value, minimum, maximum, roundTo: 0.001f);
        if (!Mathf.Approximately(value, previous))
            buffer = value.ToString("0.####");

        if (string.IsNullOrEmpty(buffer))
            buffer = value.ToString("0.####");

        Widgets.TextFieldNumeric<float>(inputRect, ref value, ref buffer, minimum, maximum);
        value = Mathf.Clamp(value, minimum, maximum);
    }
}
