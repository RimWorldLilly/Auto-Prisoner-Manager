using HarmonyLib;
using Verse;

namespace AutoPrisonerManager;

public sealed class AutoPrisonerManagerMod : Mod
{
    public const string HarmonyId = "lilly.autoprisonermanager";

    public static AutoPrisonerManagerSettings Settings { get; private set; } = new();

    public AutoPrisonerManagerMod(ModContentPack content) : base(content)
    {
        Settings = GetSettings<AutoPrisonerManagerSettings>();

        Harmony harmony = new(HarmonyId);
        harmony.PatchAll(typeof(AutoPrisonerManagerMod).Assembly);
        AutoSellerIntegration.Install(harmony);
    }

    public override string SettingsCategory()
    {
        return "APM_SettingsCategory".Translate().ToString();
    }

    public override void DoSettingsWindowContents(UnityEngine.Rect inRect)
    {
        Settings.Draw(inRect);
    }
}
