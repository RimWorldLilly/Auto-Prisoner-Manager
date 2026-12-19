using UnityEngine;
using Verse;

namespace AutoPrisonerManager;

public sealed class AutoPrisonerManagerSettings : ModSettings
{
    public bool EnableGoodwillRelease = true;
    public bool EnableAutoSeller = true;

    public override void ExposeData()
    {
        Scribe_Values.Look(ref EnableGoodwillRelease, "enableGoodwillRelease", true);
        Scribe_Values.Look(ref EnableAutoSeller, "enableAutoSeller", true);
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

        listing.CheckboxLabeled(
            "APM_EnableAutoSeller".Translate(),
            ref EnableAutoSeller);

        listing.Gap(12f);
        listing.Label("APM_SettingsExplanation".Translate());

        listing.End();
    }
}
