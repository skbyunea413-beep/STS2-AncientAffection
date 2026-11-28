using System.Reflection;
using BaseLib.Config;
using BaseLib.Config.UI;
using Godot;
using MegaCrit.Sts2.Core.Localization;

namespace AncientAffection;

internal sealed class AncientAffectionModConfig : SimpleModConfig
{
    private static AncientAffectionModConfig? _instance;
    private static string _selectedCharacterKey = AncientAffectionStore.DefaultCharacterKey;

    [ConfigHideInUI]
    public static int ConfigVersion { get; set; } = 1;

    private AncientAffectionModConfig() { }

    public static void Register()
    {
        if (_instance != null)
        {
            return;
        }

        _instance = new AncientAffectionModConfig();
        ModConfigRegistry.Register(MainFile.ModId, _instance);
    }

    public override bool VisibleInModList() => true;

    public override void SetupConfigUI(Control optionContainer)
    {
        var navigation = new HBoxContainer
        {
            Name = "AncientAffectionConfigPages",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        var ancientPage = new VBoxContainer
        {
            Name = "AncientAffectionConfigAncientsPage",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        var merchantPage = new VBoxContainer
        {
            Name = "AncientAffectionConfigMerchantPage",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Visible = false,
        };
        var rewardPage = new VBoxContainer
        {
            Name = "AncientAffectionConfigAscensionRewardsPage",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Visible = false,
        };

        void SelectPage(Control selectedPage)
        {
            ancientPage.Visible = selectedPage == ancientPage;
            merchantPage.Visible = selectedPage == merchantPage;
            rewardPage.Visible = selectedPage == rewardPage;
            SetupFocusNeighbors(optionContainer);
        }

        navigation.AddChild(CreatePageButton("ConfigPageAncients", () => SelectPage(ancientPage)));
        navigation.AddChild(CreatePageButton("ConfigPageMerchant", () => SelectPage(merchantPage)));
        navigation.AddChild(CreatePageButton("ConfigPageAscensionRewards", () => SelectPage(rewardPage)));
        optionContainer.AddChild(navigation);
        optionContainer.AddChild(ancientPage);
        optionContainer.AddChild(merchantPage);
        optionContainer.AddChild(rewardPage);

        _selectedCharacterKey = AncientAffectionStore.ResolveCurrentCharacterKey();

        var generalSection = CreateCollapsibleSection("GeneralSettings");
        ancientPage.AddChild(generalSection);
        foreach (string propertyName in new[]
        {
            nameof(AffectionRelicUpgradesEnabled),
            nameof(RedChoicesDisabled),
            nameof(SpeechBubblesEnabled),
            nameof(WaifuIntegrationEnabled),
            nameof(WaifuTouchAffectionEnabled),
            nameof(NeowAscensionChancePercent),
            nameof(AscensionEnemyBuffEffectsEnabled),
            nameof(HellModeEnabled),
            nameof(AscensionEnemyHpIncreasePercent),
            nameof(AscensionEnemyDamageIncreasePercent),
        })
        {
            generalSection.ContentContainer.AddChild(GenerateOptionFromProperty(GetConfigProperty(propertyName)));
        }

        AddSection(
            ancientPage,
            "BirthdaySettings",
            nameof(BirthdayMonth),
            nameof(BirthdayDay));

        var characterBar = new HBoxContainer
        {
            Name = "AncientAffectionCharacterSelectorBar",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        characterBar.AddThemeConstantOverride("separation", 6);
        ancientPage.AddChild(characterBar);

        var ancientSectionsContainer = new VBoxContainer
        {
            Name = "AncientAffectionCharacterSections",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        ancientPage.AddChild(ancientSectionsContainer);

        void RebuildCharacterUI()
        {
            foreach (Node child in characterBar.GetChildren())
            {
                characterBar.RemoveChild(child);
                child.QueueFree();
            }

            foreach (Node child in ancientSectionsContainer.GetChildren())
            {
                ancientSectionsContainer.RemoveChild(child);
                child.QueueFree();
            }

            IReadOnlyList<string> characterKeys = AncientAffectionStore.GetKnownCharacterKeys();
            if (!characterKeys.Any(k => string.Equals(k, _selectedCharacterKey, StringComparison.OrdinalIgnoreCase)))
            {
                _selectedCharacterKey = characterKeys.FirstOrDefault() ?? AncientAffectionStore.DefaultCharacterKey;
            }

            foreach (string charKey in characterKeys)
            {
                string title = LocString.GetIfExists("characters", $"{charKey}.title")?.GetFormattedText() ?? charKey;
                bool isSelected = string.Equals(charKey, _selectedCharacterKey, StringComparison.OrdinalIgnoreCase);
                string label = isSelected ? $"▶ {title}" : title;
                NConfigButton charButton = CreateRawButtonControl(label, () =>
                {
                    _selectedCharacterKey = charKey;
                    RebuildCharacterUI();
                });
                charButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
                characterBar.AddChild(charButton);
            }

            AddAncientSection(ancientSectionsContainer, "NeowSection", nameof(NeowAffection), nameof(NeowMarried));
            AddAncientSection(ancientSectionsContainer, "OrobasSection", nameof(OrobasAffection), nameof(OrobasMarried));
            AddAncientSection(ancientSectionsContainer, "NonupeipeSection", nameof(NonupeipeAffection), nameof(NonupeipeMarried));
            AddAncientSection(ancientSectionsContainer, "PaelSection", nameof(PaelAffection), nameof(PaelMarried));
            AddAncientSection(ancientSectionsContainer, "DarvSection", nameof(DarvAffection), nameof(DarvMarried));
            AddAncientSection(ancientSectionsContainer, "TezcataraSection", nameof(TezcataraAffection), nameof(TezcataraMarried));
            string vakuuValueProp = AncientStoryConversations.IsVakuuResistanceMode(AncientAffectionStore.VakuuKey, _selectedCharacterKey)
                ? nameof(VakuuResistance)
                : nameof(VakuuAffection);
            AddAncientSection(ancientSectionsContainer, "VakuuSection", vakuuValueProp, nameof(VakuuMarried));
            AddAncientSection(ancientSectionsContainer, "TanxSection", nameof(TanxAffection), nameof(TanxMarried));

            SetupFocusNeighbors(optionContainer);
        }

        string resetLabel = LocString.GetIfExists("settings_ui", "ANCIENTAFFECTION-RESET_ALL_AFFECTION.title")
            ?.GetFormattedText() ?? "Reset All Affection";
        NConfigButton resetButton = CreateRawButtonControl(resetLabel, () =>
        {
            AncientAffectionStore.ResetAllRelationships();
            RebuildCharacterUI();
        });
        resetButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        generalSection.ContentContainer.AddChild(resetButton);

        RebuildCharacterUI();

        AddSection(merchantPage, "MerchantSettings", nameof(MerchantAffection));
        AddSection(
            rewardPage,
            "NeowAidSettings",
            nameof(NeowAidTriggerChancePercent));
        AddSection(
            rewardPage,
            "AscensionRewardRelics",
            nameof(AscensionNeowAid),
            nameof(AscensionMoltenEgg),
            nameof(AscensionFrozenEgg),
            nameof(AscensionToxicEgg),
            nameof(AscensionMeatCleaver),
            nameof(AscensionBoomingConch),
            nameof(AscensionFishingRod),
            nameof(AscensionStoneHumidifier));
        AddSection(
            rewardPage,
            "HellRewardRelics",
            nameof(HellNeowAid),
            nameof(HellMoltenEgg),
            nameof(HellFrozenEgg),
            nameof(HellToxicEgg),
            nameof(HellMeatCleaver),
            nameof(HellPaelsLegion),
            nameof(HellLoomingFruit),
            nameof(HellDingyRug),
            nameof(HellBelovedSai),
            nameof(HellBelovedWingedBoots),
            nameof(HellMembershipCard),
            nameof(HellTheCourier),
            nameof(HellBoomingConch),
            nameof(HellStoneHumidifier));

        SetupFocusNeighbors(optionContainer);
    }

    private NConfigButton CreatePageButton(string labelKey, Action onPressed)
    {
        NConfigButton button = CreateRawButtonControl(
            new MegaCrit.Sts2.Core.Localization.LocString("settings_ui", $"ANCIENTAFFECTION-{ToSlug(labelKey)}.title")
                .GetFormattedText(),
            onPressed);
        button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        return button;
    }

    private static string ToSlug(string value) => string.Concat(value.Select((character, index) =>
        index > 0 && char.IsUpper(character) ? $"_{character}" : character.ToString())).ToUpperInvariant();

    private void AddAncientSection(Control optionContainer, string sectionName, string affectionProperty, string marriedProperty) =>
        AddSection(optionContainer, sectionName, affectionProperty, marriedProperty);

    private void AddSection(Control optionContainer, string sectionName, params string[] propertyNames)
    {
        var section = CreateCollapsibleSection(sectionName);
        ((Node)optionContainer).AddChild(section);

        foreach (string propertyName in propertyNames)
        {
            section.ContentContainer.AddChild(GenerateOptionFromProperty(GetConfigProperty(propertyName)));
        }
    }

    private static PropertyInfo GetConfigProperty(string propertyName) =>
        typeof(AncientAffectionModConfig).GetProperty(
            propertyName,
            BindingFlags.Public | BindingFlags.Static)
        ?? throw new MissingMemberException(nameof(AncientAffectionModConfig), propertyName);

    [ConfigIgnore]
    public static bool AffectionRelicUpgradesEnabled
    {
        get => AncientAffectionStore.AffectionRelicUpgradesEnabled;
        set => AncientAffectionStore.SetAffectionRelicUpgradesEnabled(value);
    }

    [ConfigIgnore]
    public static bool RedChoicesDisabled
    {
        get => AncientAffectionStore.RedChoicesDisabled;
        set => AncientAffectionStore.SetRedChoicesDisabled(value);
    }

    [ConfigIgnore]
    public static bool SpeechBubblesEnabled
    {
        get => AncientAffectionStore.SpeechBubblesEnabled;
        set => AncientAffectionStore.SetSpeechBubblesEnabled(value);
    }

    [ConfigIgnore]
    public static bool WaifuIntegrationEnabled
    {
        get => AncientAffectionStore.WaifuIntegrationEnabled;
        set => AncientAffectionStore.SetWaifuIntegrationEnabled(value);
    }

    [ConfigIgnore]
    public static bool WaifuTouchAffectionEnabled
    {
        get => AncientAffectionStore.WaifuTouchAffectionEnabled;
        set => AncientAffectionStore.SetWaifuTouchAffectionEnabled(value);
    }

    [ConfigIgnore]
    [ConfigSlider(0, 100, 1, Format = "{0:0}%")]
    public static int NeowAscensionChancePercent
    {
        get => AncientAffectionStore.NeowAscensionChancePercent;
        set => AncientAffectionStore.SetNeowAscensionChancePercent(value);
    }

    [ConfigIgnore]
    [ConfigSlider(0, 100, 1, Format = "{0:0}%")]
    public static int NeowAidTriggerChancePercent
    {
        get => AncientAffectionStore.NeowAidTriggerChancePercent;
        set => AncientAffectionStore.SetNeowAidTriggerChancePercent(value);
    }

    [ConfigIgnore]
    public static bool AscensionEnemyBuffEffectsEnabled
    {
        get => AncientAffectionStore.AscensionEnemyBuffEffectsEnabled;
        set => AncientAffectionStore.SetAscensionEnemyBuffEffectsEnabled(value);
    }

    [ConfigIgnore]
    public static bool HellModeEnabled
    {
        get => AncientAffectionStore.HellModeEnabled;
        set => AncientAffectionStore.SetHellModeEnabled(value);
    }

    [ConfigIgnore]
    [ConfigSlider(0, 300, 5, Format = "+{0:0}%")]
    public static int AscensionEnemyHpIncreasePercent
    {
        get => AncientAffectionStore.AscensionEnemyHpIncreasePercent;
        set => AncientAffectionStore.SetAscensionEnemyHpIncreasePercent(value);
    }

    [ConfigIgnore]
    [ConfigSlider(0, 300, 5, Format = "+{0:0}%")]
    public static int AscensionEnemyDamageIncreasePercent
    {
        get => AncientAffectionStore.AscensionEnemyDamageIncreasePercent;
        set => AncientAffectionStore.SetAscensionEnemyDamageIncreasePercent(value);
    }

    [ConfigIgnore]
    [ConfigSlider(1, 12, 1)]
    public static int BirthdayMonth
    {
        get => AncientAffectionStore.GetBirthday()?.Month ?? 1;
        set
        {
            int month = Math.Clamp(value, 1, 12);
            int day = AncientAffectionStore.GetBirthday()?.Day ?? 1;
            AncientAffectionStore.SetBirthday(month, Math.Min(day, DaysInBirthdayMonth(month)));
        }
    }

    [ConfigIgnore]
    [ConfigSlider(1, 31, 1)]
    public static int BirthdayDay
    {
        get => AncientAffectionStore.GetBirthday()?.Day ?? 1;
        set
        {
            int month = AncientAffectionStore.GetBirthday()?.Month ?? 1;
            AncientAffectionStore.SetBirthday(month, Math.Clamp(value, 1, DaysInBirthdayMonth(month)));
        }
    }

    [ConfigIgnore]
    [ConfigSlider(0, AncientAffectionStore.MerchantMaxAffection, 5)]
    public static int MerchantAffection
    {
        get => AncientAffectionStore.GetMerchantAffection();
        set => AncientAffectionStore.SetMerchantAffection(value);
    }

    [ConfigIgnore] public static bool AscensionNeowAid { get => GetRewardToggle(AscensionRewardRelicSettings.AscensionNeowAid); set => SetRewardToggle(AscensionRewardRelicSettings.AscensionNeowAid, value); }
    [ConfigIgnore] public static bool AscensionMoltenEgg { get => GetRewardToggle(AscensionRewardRelicSettings.AscensionMoltenEgg); set => SetRewardToggle(AscensionRewardRelicSettings.AscensionMoltenEgg, value); }
    [ConfigIgnore] public static bool AscensionFrozenEgg { get => GetRewardToggle(AscensionRewardRelicSettings.AscensionFrozenEgg); set => SetRewardToggle(AscensionRewardRelicSettings.AscensionFrozenEgg, value); }
    [ConfigIgnore] public static bool AscensionToxicEgg { get => GetRewardToggle(AscensionRewardRelicSettings.AscensionToxicEgg); set => SetRewardToggle(AscensionRewardRelicSettings.AscensionToxicEgg, value); }
    [ConfigIgnore] public static bool AscensionMeatCleaver { get => GetRewardToggle(AscensionRewardRelicSettings.AscensionMeatCleaver); set => SetRewardToggle(AscensionRewardRelicSettings.AscensionMeatCleaver, value); }
    [ConfigIgnore] public static bool AscensionBoomingConch { get => GetRewardToggle(AscensionRewardRelicSettings.AscensionBoomingConch, false); set => SetRewardToggle(AscensionRewardRelicSettings.AscensionBoomingConch, value); }
    [ConfigIgnore] public static bool AscensionFishingRod { get => GetRewardToggle(AscensionRewardRelicSettings.AscensionFishingRod, false); set => SetRewardToggle(AscensionRewardRelicSettings.AscensionFishingRod, value); }
    [ConfigIgnore] public static bool AscensionStoneHumidifier { get => GetRewardToggle(AscensionRewardRelicSettings.AscensionStoneHumidifier, false); set => SetRewardToggle(AscensionRewardRelicSettings.AscensionStoneHumidifier, value); }

    [ConfigIgnore] public static bool HellNeowAid { get => GetRewardToggle(AscensionRewardRelicSettings.HellNeowAid); set => SetRewardToggle(AscensionRewardRelicSettings.HellNeowAid, value); }
    [ConfigIgnore] public static bool HellMoltenEgg { get => GetRewardToggle(AscensionRewardRelicSettings.HellMoltenEgg); set => SetRewardToggle(AscensionRewardRelicSettings.HellMoltenEgg, value); }
    [ConfigIgnore] public static bool HellFrozenEgg { get => GetRewardToggle(AscensionRewardRelicSettings.HellFrozenEgg); set => SetRewardToggle(AscensionRewardRelicSettings.HellFrozenEgg, value); }
    [ConfigIgnore] public static bool HellToxicEgg { get => GetRewardToggle(AscensionRewardRelicSettings.HellToxicEgg); set => SetRewardToggle(AscensionRewardRelicSettings.HellToxicEgg, value); }
    [ConfigIgnore] public static bool HellMeatCleaver { get => GetRewardToggle(AscensionRewardRelicSettings.HellMeatCleaver); set => SetRewardToggle(AscensionRewardRelicSettings.HellMeatCleaver, value); }
    [ConfigIgnore] public static bool HellPaelsLegion { get => GetRewardToggle(AscensionRewardRelicSettings.HellPaelsLegion); set => SetRewardToggle(AscensionRewardRelicSettings.HellPaelsLegion, value); }
    [ConfigIgnore] public static bool HellLoomingFruit { get => GetRewardToggle(AscensionRewardRelicSettings.HellLoomingFruit); set => SetRewardToggle(AscensionRewardRelicSettings.HellLoomingFruit, value); }
    [ConfigIgnore] public static bool HellDingyRug { get => GetRewardToggle(AscensionRewardRelicSettings.HellDingyRug); set => SetRewardToggle(AscensionRewardRelicSettings.HellDingyRug, value); }
    [ConfigIgnore] public static bool HellBelovedSai { get => GetRewardToggle(AscensionRewardRelicSettings.HellBelovedSai); set => SetRewardToggle(AscensionRewardRelicSettings.HellBelovedSai, value); }
    [ConfigIgnore] public static bool HellBelovedWingedBoots { get => GetRewardToggle(AscensionRewardRelicSettings.HellBelovedWingedBoots); set => SetRewardToggle(AscensionRewardRelicSettings.HellBelovedWingedBoots, value); }
    [ConfigIgnore] public static bool HellMembershipCard { get => GetRewardToggle(AscensionRewardRelicSettings.HellMembershipCard, false); set => SetRewardToggle(AscensionRewardRelicSettings.HellMembershipCard, value); }
    [ConfigIgnore] public static bool HellTheCourier { get => GetRewardToggle(AscensionRewardRelicSettings.HellTheCourier, false); set => SetRewardToggle(AscensionRewardRelicSettings.HellTheCourier, value); }
    [ConfigIgnore] public static bool HellBoomingConch { get => GetRewardToggle(AscensionRewardRelicSettings.HellBoomingConch, false); set => SetRewardToggle(AscensionRewardRelicSettings.HellBoomingConch, value); }
    [ConfigIgnore] public static bool HellStoneHumidifier { get => GetRewardToggle(AscensionRewardRelicSettings.HellStoneHumidifier, false); set => SetRewardToggle(AscensionRewardRelicSettings.HellStoneHumidifier, value); }

    [ConfigIgnore]
    [ConfigSlider(AncientAffectionStore.MinAffection, AncientAffectionStore.MarriageProposalAffection, 5)]
    public static int NeowAffection
    {
        get => GetAffection(AncientAffectionStore.NeowKey);
        set => SetAffection(AncientAffectionStore.NeowKey, value);
    }

    [ConfigIgnore]
    public static bool NeowMarried
    {
        get => GetMarried(AncientAffectionStore.NeowKey);
        set => SetMarried(AncientAffectionStore.NeowKey, value);
    }

    [ConfigIgnore]
    [ConfigSlider(AncientAffectionStore.MinAffection, AncientAffectionStore.MarriageProposalAffection, 5)]
    public static int OrobasAffection
    {
        get => GetAffection(AncientAffectionStore.OrobasKey);
        set => SetAffection(AncientAffectionStore.OrobasKey, value);
    }

    [ConfigIgnore]
    public static bool OrobasMarried
    {
        get => GetMarried(AncientAffectionStore.OrobasKey);
        set => SetMarried(AncientAffectionStore.OrobasKey, value);
    }

    [ConfigIgnore]
    [ConfigSlider(AncientAffectionStore.MinAffection, AncientAffectionStore.MarriageProposalAffection, 5)]
    public static int NonupeipeAffection
    {
        get => GetAffection(AncientAffectionStore.NonupeipeKey);
        set => SetAffection(AncientAffectionStore.NonupeipeKey, value);
    }

    [ConfigIgnore]
    public static bool NonupeipeMarried
    {
        get => GetMarried(AncientAffectionStore.NonupeipeKey);
        set => SetMarried(AncientAffectionStore.NonupeipeKey, value);
    }

    [ConfigIgnore]
    [ConfigSlider(AncientAffectionStore.MinAffection, AncientAffectionStore.MarriageProposalAffection, 5)]
    public static int PaelAffection
    {
        get => GetAffection(AncientAffectionStore.PaelKey);
        set => SetAffection(AncientAffectionStore.PaelKey, value);
    }

    [ConfigIgnore]
    public static bool PaelMarried
    {
        get => GetMarried(AncientAffectionStore.PaelKey);
        set => SetMarried(AncientAffectionStore.PaelKey, value);
    }

    [ConfigIgnore]
    [ConfigSlider(AncientAffectionStore.MinAffection, AncientAffectionStore.MarriageProposalAffection, 5)]
    public static int DarvAffection
    {
        get => GetAffection(AncientAffectionStore.DarvKey);
        set => SetAffection(AncientAffectionStore.DarvKey, value);
    }

    [ConfigIgnore]
    public static bool DarvMarried
    {
        get => GetMarried(AncientAffectionStore.DarvKey);
        set => SetMarried(AncientAffectionStore.DarvKey, value);
    }

    [ConfigIgnore]
    [ConfigSlider(AncientAffectionStore.MinAffection, AncientAffectionStore.MarriageProposalAffection, 5)]
    public static int TezcataraAffection
    {
        get => GetAffection(AncientAffectionStore.TezcataraKey);
        set => SetAffection(AncientAffectionStore.TezcataraKey, value);
    }

    [ConfigIgnore]
    public static bool TezcataraMarried
    {
        get => GetMarried(AncientAffectionStore.TezcataraKey);
        set => SetMarried(AncientAffectionStore.TezcataraKey, value);
    }

    [ConfigIgnore]
    [ConfigSlider(AncientAffectionStore.MinAffection, AncientAffectionStore.MarriageProposalAffection, 5)]
    public static int VakuuAffection
    {
        get => GetAffection(AncientAffectionStore.VakuuKey);
        set => SetAffection(AncientAffectionStore.VakuuKey, value);
    }

    [ConfigIgnore]
    [ConfigSlider(AncientAffectionStore.MinAffection, AncientAffectionStore.MarriageProposalAffection, 5)]
    public static int VakuuResistance
    {
        get => GetAffection(AncientAffectionStore.VakuuKey);
        set => SetAffection(AncientAffectionStore.VakuuKey, value);
    }

    [ConfigIgnore]
    public static bool VakuuMarried
    {
        get => GetMarried(AncientAffectionStore.VakuuKey);
        set => SetMarried(AncientAffectionStore.VakuuKey, value);
    }

    [ConfigIgnore]
    [ConfigSlider(AncientAffectionStore.MinAffection, AncientAffectionStore.MarriageProposalAffection, 5)]
    public static int TanxAffection
    {
        get => GetAffection(AncientAffectionStore.TanxKey);
        set => SetAffection(AncientAffectionStore.TanxKey, value);
    }

    [ConfigIgnore]
    public static bool TanxMarried
    {
        get => GetMarried(AncientAffectionStore.TanxKey);
        set => SetMarried(AncientAffectionStore.TanxKey, value);
    }

    private static int GetAffection(string ancientKey) =>
        AncientAffectionStore.Get(ancientKey, _selectedCharacterKey);

    private static int DaysInBirthdayMonth(int month) =>
        month == 2 ? 29 : DateTime.DaysInMonth(2024, month);

    private static void SetAffection(string ancientKey, int value) =>
        AncientAffectionStore.Set(ancientKey, value, _selectedCharacterKey);

    private static bool GetMarried(string ancientKey) =>
        AncientAffectionStore.IsMarried(ancientKey, _selectedCharacterKey);

    private static void SetMarried(string ancientKey, bool married) =>
        AncientAffectionStore.SetMarried(ancientKey, married, _selectedCharacterKey);

    private static bool GetRewardToggle(string key, bool defaultEnabled = true) =>
        AscensionRewardRelicSettings.IsEnabled(key, defaultEnabled);

    private static void SetRewardToggle(string key, bool enabled) =>
        AscensionRewardRelicSettings.SetEnabled(key, enabled);
}
