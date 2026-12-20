using VikingLib.UI.Hub.Core;

namespace VikingHubPreview;

public static class MockTabData
{
    public static HubView CreateLandingView()
    {
        var view = new HubView
        {
            Id = "LandingView",
            ViewTitle = "VikingHub",
            ShowBackToHub = false
        };

        view.Tabs.Add(new HubTabItem("stats", "Stats", isActive: false));
        view.Tabs.Add(new HubTabItem("skills", "Skills", isActive: false, badge: "2"));
        view.Tabs.Add(new HubTabItem("nutrition", "Nutrition", isActive: false));
        view.Tabs.Add(new HubTabItem("climate", "Climate", isActive: false));
        view.Tabs.Add(new HubTabItem("rites", "Rites", isActive: false));

        var scroll = new ScrollColumnNode
        {
            Id = "LandingScroll",
            ItemGap = 12f
        };

        var grid = new BentoGridNode
        {
            Id = "LandingPortalGrid",
            Columns = 3,
            MaxWidth = 1120f,
            CellMinHeight = 168f,
            CellMaxHeight = 168f,
            CenterHorizontally = true,
            CenterVertically = false
        };

        grid.Items.Add(new PortalTileNode
        {
            Id = "Portal_Stats",
            IconKey = "hub_stats",
            Title = "Stats",
            Description = "HP 94/94 • Stam 107/107 • Armor 69",
            IsSelected = false
        });

        grid.Items.Add(new PortalTileNode
        {
            Id = "Portal_Skills",
            IconKey = "hub_skills",
            Title = "Skills",
            Description = "Weapons 23 • Defense 15\nMobility 18 • Resources 21",
            AlertBadge = "2 Unspent",
            IsSelected = false
        });

        grid.Items.Add(new PortalTileNode
        {
            Id = "Portal_Nutrition",
            IconKey = "hub_nutrition",
            Title = "Nutrition",
            Description = "3/3 Active Meals • 1 Unique Dish",
            IsSelected = false
        });

        grid.Items.Add(new PortalTileNode
        {
            Id = "Portal_Climate",
            IconKey = "hub_climate",
            Title = "Climate",
            Description = "Body 21.4°C • Ambient 14.2°C",
            IsSelected = false
        });

        grid.Items.Add(new PortalTileNode
        {
            Id = "Portal_Rites",
            IconKey = "hub_rites",
            Title = "Rites",
            Description = "Comfort 13 • 3/4 Rites Active",
            AlertBadge = "Rested",
            IsSelected = false
        });

        scroll.Children.Add(grid);
        view.Root = scroll;
        return view;
    }

    public static HubView CreateStatsView(string? searchQuery = null)
    {
        var view = new HubView
        {
            Id = "StatsView",
            ViewTitle = "VikingHub",
            ShowBackToHub = true
        };

        view.Tabs.Add(new HubTabItem("skills", "Skills", isActive: false, badge: "2"));
        view.Tabs.Add(new HubTabItem("nutrition", "Nutrition", isActive: false));
        view.Tabs.Add(new HubTabItem("stats", "Stats", isActive: true));
        view.Tabs.Add(new HubTabItem("clans", "Clans", isActive: false, badge: "1"));

        var leftCol = new ScrollColumnNode
        {
            Id = "StatsLeftColumn",
            ItemGap = 12f
        };

        var vitalsCard = new CardNode
        {
            Id = "Card_CoreVitals",
            Title = "Core Vitals",
            HeaderBadge = "Healthy"
        };
        vitalsCard.Children.Add(new ProgressBarNode
        {
            Id = "Bar_Health",
            Label = "Health",
            Value = 185f,
            Max = 185f,
            ValueText = "185 / 185",
            ToneKey = "health"
        });
        vitalsCard.Children.Add(new ProgressBarNode
        {
            Id = "Bar_Stamina",
            Label = "Stamina",
            Value = 140f,
            Max = 140f,
            ValueText = "140 / 140",
            ToneKey = "stamina"
        });
        vitalsCard.Children.Add(new ProgressBarNode
        {
            Id = "Bar_Eitr",
            Label = "Eitr",
            Value = 65f,
            Max = 80f,
            ValueText = "65 / 80",
            ToneKey = "eitr"
        });
        vitalsCard.Children.Add(new ProgressBarNode
        {
            Id = "Bar_Weight",
            Label = "Carry Weight",
            Value = 320f,
            Max = 450f,
            ValueText = "320 / 450 kg",
            ToneKey = "weight"
        });
        vitalsCard.Children.Add(new StatRowNode { Id = "Stat_Armor", Label = "Total Armor", Value = "64", Highlight = true });
        vitalsCard.Children.Add(new StatRowNode { Id = "Stat_MoveSpeed", Label = "Move Speed", SingleSource = "Light Armor", Value = "108%", ToneKey = "positive", Breakdown = new StatBreakdown() });
        vitalsCard.Children.Add(new StatRowNode { Id = "Stat_HpRegen", Label = "Health Regen", SingleSource = "Rested + Hearth", Value = "+14.2", Unit = "/s", ToneKey = "positive", Breakdown = new StatBreakdown() });
        leftCol.Children.Add(vitalsCard);

        var resistCard = new CardNode
        {
            Id = "Card_Resistances",
            Title = "Resistances",
            Subtitle = "Equipment, mead & biome modifiers"
        };
        var resistGrid = new IconGridNode
        {
            Id = "ResistancesGrid",
            Columns = 3,
            TileHeight = 82f
        };
        resistGrid.Items.Add(new IconTileItem("elem_fire", "Fire", "+25%", "positive"));
        resistGrid.Items.Add(new IconTileItem("elem_frost", "Frost", "+40%", "positive"));
        resistGrid.Items.Add(new IconTileItem("elem_lightning", "Lightning", "0%"));
        resistGrid.Items.Add(new IconTileItem("elem_poison", "Poison", "+15%", "positive"));
        resistGrid.Items.Add(new IconTileItem("elem_spirit", "Spirit", "0%"));
        resistGrid.Items.Add(new IconTileItem("elem_physical", "Physical", "12/18/10%"));
        resistCard.Children.Add(resistGrid);
        leftCol.Children.Add(resistCard);

        var bento = new BentoGridNode
        {
            Id = "StatsBentoGrid",
            Columns = 2
        };

        var offenseCard = new CardNode
        {
            Id = "Card_Offense",
            IconKey = "cat_offense",
            Title = "Offense",
            HeaderBadge = "5 stats",
            IsExpandable = true,
            IsExpanded = true
        };

        var meleeBreakdown = new StatBreakdown();
        meleeBreakdown.Entries.Add(new StatBreakdownEntry("Swords Mastery", "+12%", "increased"));
        meleeBreakdown.Entries.Add(new StatBreakdownEntry("Well-Fed", "+6%", "increased"));
        meleeBreakdown.Entries.Add(new StatBreakdownEntry("Berserker Mead", "×1.11", "multiplier"));
        offenseCard.Children.Add(new StatRowNode
        {
            Id = "Stat_Offense_MeleeDamage",
            Label = "Melee Damage",
            Value = "+24%",
            ToneKey = "positive",
            IsExpanded = true,
            Breakdown = meleeBreakdown
        });

        offenseCard.Children.Add(new StatRowNode
        {
            Id = "Stat_Offense_CritChance",
            Label = "Crit Chance",
            Value = "14.5%",
            ToneKey = "accent",
            Breakdown = new StatBreakdown()
        });
        offenseCard.Children.Add(new StatRowNode { Id = "Stat_Offense_CritMultiplier", Label = "Crit Multiplier", Value = "175%" });
        offenseCard.Children.Add(new StatRowNode { Id = "Stat_Offense_AttackSpeed", Label = "Attack Speed", SingleSource = "Nimble", Value = "+10%", ToneKey = "positive", Breakdown = new StatBreakdown() });
        offenseCard.Children.Add(new StatRowNode { Id = "Stat_Offense_BackstabBonus", Label = "Backstab Bonus", Value = "3.0x" });
        bento.Items.Add(offenseCard);

        bento.Items.Add(BuildCategoryCard("Defense", "cat_defense", "4 stats", new (string, string?, string, string?, bool)[]
        {
            ("Block Power", null, "88", "accent", true),
            ("Parry Bonus", null, "2.5x", null, false),
            ("Dodge Stamina", "Light Armor", "-15%", "positive", true),
            ("Stagger Resist", "Heavy Armor", "+20%", "positive", true)
        }));

        bento.Items.Add(BuildCategoryCard("Mobility", "cat_mobility", "4 stats", new (string, string?, string, string?, bool)[]
        {
            ("Run Speed", "Run Skill", "+8%", "positive", true),
            ("Jump Height", "Jump Skill", "+12%", "positive", true),
            ("Swim Stamina", "Swim Skill", "-20%", "positive", true),
            ("Sneak Noise", "Sneak Skill", "-25%", "positive", true)
        }));

        bento.Items.Add(BuildCategoryCard("Gathering", "cat_gathering", "4 stats", new (string, string?, string, string?, bool)[]
        {
            ("Woodcutting", "Axes Skill", "+30%", "positive", true),
            ("Mining Yield", "Pickaxes Skill", "+18%", "positive", true),
            ("Pickaxe Speed", "Mining Skill", "+15%", "positive", true),
            ("Foraging Bonus", null, "0%", null, false)
        }));

        bento.Items.Add(BuildCategoryCard("Crafting", "cat_crafting", "4 stats", new (string, string?, string, string?, bool)[]
        {
            ("Craft Quality", "Forge Lv 3", "+12%", "accent", true),
            ("Repair Cost", "Workbench Lv 4", "-25%", "positive", true),
            ("Smelt Speed", "Smelting Perk", "+20%", "positive", true),
            ("Fuel Efficiency", null, "0%", null, false)
        }));

        bento.Items.Add(BuildCategoryCard("Magic", "cat_magic", "4 stats", new (string, string?, string, string?, bool)[]
        {
            ("Eitr Regen", "Rested", "+22%", "positive", true),
            ("Spell Power", null, "+18%", "accent", true),
            ("Elemental Mastery", "Elemental Magic", "+12%", "accent", true),
            ("Cast Cost", null, "0%", null, false)
        }));

        var filterBar = new FilterBarNode
        {
            Id = "StatsFilterBar",
            SearchText = searchQuery ?? string.Empty,
            Placeholder = "Search stats, modifiers, or sources..."
        };
        filterBar.Chips.Add(new FilterChip("all", "All", true));
        filterBar.Chips.Add(new FilterChip("offense", "Offense", false));
        filterBar.Chips.Add(new FilterChip("defense", "Defense", false));
        filterBar.Chips.Add(new FilterChip("mobility", "Mobility", false));
        filterBar.Chips.Add(new FilterChip("gathering", "Gathering", false));
        filterBar.Chips.Add(new FilterChip("crafting", "Crafting", false));
        filterBar.Chips.Add(new FilterChip("magic", "Magic", false));

        var masterDetail = new MasterDetailNode
        {
            Id = "StatsMasterDetail",
            MasterRatio = 0.33f,
            Master = leftCol,
            Detail = bento
        };

        var statsRoot = new ScrollColumnNode
        {
            Id = "StatsPinnedRoot",
            ItemGap = 12f
        };
        statsRoot.Children.Add(filterBar);
        statsRoot.Children.Add(masterDetail);

        if (!string.IsNullOrWhiteSpace(searchQuery))
            ApplySearchFilter(statsRoot, searchQuery.Trim());

        view.Root = statsRoot;
        return view;
    }

    private static void ApplySearchFilter(HubNode node, string query)
    {
        switch (node)
        {
            case StatRowNode row:
            {
                bool match = row.Label.Contains(query, StringComparison.OrdinalIgnoreCase);
                row.IsSearchMatch = match;
                row.IsDimmed = !match;
                break;
            }
            case IconGridNode grid:
            {
                foreach (IconTileItem item in grid.Items)
                {
                    bool match = item.Label.Contains(query, StringComparison.OrdinalIgnoreCase);
                    item.IsSearchMatch = match;
                    item.IsDimmed = !match;
                }
                break;
            }
            default:
            {
                foreach (HubNode child in node.GetChildren())
                    ApplySearchFilter(child, query);
                break;
            }
        }
    }

    private static CardNode BuildCategoryCard(
        string title,
        string iconKey,
        string badge,
        (string label, string? singleSource, string value, string? tone, bool hasBreakdown)[] rows)
    {
        var card = new CardNode
        {
            Id = $"Card_{title}",
            IconKey = iconKey,
            Title = title,
            HeaderBadge = badge,
            IsExpandable = true,
            IsExpanded = true
        };

        foreach (var (label, singleSource, value, tone, hasBreakdown) in rows)
        {
            card.Children.Add(new StatRowNode
            {
                Id = $"Stat_{title}_{label.Replace(" ", "")}",
                Label = label,
                SingleSource = singleSource,
                Value = value,
                ToneKey = tone,
                Breakdown = hasBreakdown ? new StatBreakdown() : null
            });
        }

        return card;
    }
}
