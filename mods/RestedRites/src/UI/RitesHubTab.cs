#nullable enable
using System;
using System.Collections.Generic;
using RestedRites.Patches;
using RestedRites.Rites;
using RestedRites.Services;
using UnityEngine;
using VikingLib.Stats;
using VikingLib.UI.Hub;
using VikingLib.UI.Hub.Core;
using VikingLib.UI.Hub.Rendering;

namespace RestedRites.UI
{
    /// <summary>
    /// Structured <see cref="IStructuredHubTab"/> displaying Comfort Reservoir tiers,
    /// active Rite &amp; Set Synergy bonuses, and attuned slot ordering inside <see cref="VikingHubDialog"/>.
    /// </summary>
    public sealed class RitesHubTab : IStructuredHubTab
    {
        public const string TabId = "rites";
        private const string IconKey = "rr_hub_rites";
        private const string PortalSubtitle = "Attuned trophy order, active rite bonuses & comfort reservoir.";

        public string Id => TabId;
        public string DisplayName => "Rites";
        public int SortOrder => 50;

        public Sprite? HubIcon
        {
            get
            {
                if (!_iconLoaded)
                {
                    _iconLoaded = true;
                    _hubIcon = VikingHubTheme.LoadEmbeddedSprite(typeof(RitesHubTab).Assembly, "hub_rites.png");
                    if (_hubIcon != null)
                    {
                        HubSpriteAtlas.RegisterExternalSprite(IconKey, _hubIcon);
                    }
                }
                return _hubIcon;
            }
        }

        private static Sprite? _hubIcon;
        private static bool _iconLoaded;

        public HubPortalSummary GetPortalSummary()
        {
            Player? player = Player.m_localPlayer;
            if (player == null)
            {
                return new HubPortalSummary("No active character", subtitle: PortalSubtitle);
            }

            var rested = GetRestedEffect(player);
            int comfort = ResolveDisplayComfort(player, rested);
            var entries = AttunementManager.GetAttunedEntries(player);
            int unlockedSlots = rested != null ? AttunementManager.GetMaxSlots(comfort) : 0;
            int activeCount = Math.Min(entries.Count, unlockedSlots);

            string? activeSetSummary = GetFirstActiveSetName(entries, activeCount);
            string statusLine = activeSetSummary != null
                ? $"Comfort {comfort} • {activeCount}/4 Rites Active • {activeSetSummary}"
                : $"Comfort {comfort} • {activeCount}/4 Rites Active";

            var pips = new List<HubPortalPip>(AttunementManager.MaxStoredTrophies);
            for (int i = 0; i < AttunementManager.MaxStoredTrophies; i++)
            {
                bool occupied = i < entries.Count;
                bool active = occupied && i < activeCount;
                string label = $"Slot {i + 1}";
                pips.Add(new HubPortalPip(label, isFilled: active, toneKey: active ? "positive" : null));
            }

            return new HubPortalSummary(
                statusLine: statusLine,
                alertBadge: rested != null ? "Rested" : null,
                subtitle: PortalSubtitle,
                pips: pips);
        }

        public HubView BuildView(HubViewContext ctx)
        {
            var view = new HubView
            {
                ViewTitle = "Rested Rites",
                ShowBackToHub = true
            };

            Player? player = Player.m_localPlayer;
            if (player == null)
            {
                view.Root = new TextNode("No active character.", TextStyle.Muted, TextAlign.Center);
                return view;
            }

            var rested = GetRestedEffect(player);
            int comfort = ResolveDisplayComfort(player, rested);
            bool isRested = rested != null;

            var scroll = new ScrollColumnNode { Id = "RitesScroll", ItemGap = 12f };
            var bento = new BentoGridNode { Id = "RitesBento", Columns = 2 };

            // Column 0: Comfort Reservoir + Active Bonuses & Set Synergies
            CardNode reservoirCard = BuildComfortReservoirCard(player, rested, comfort, ctx);
            reservoirCard.PreferredColumn = 0;
            bento.Items.Add(reservoirCard);

            CardNode bonusesCard = BuildActiveBonusesCard(player, isRested, comfort);
            bonusesCard.PreferredColumn = 0;
            bento.Items.Add(bonusesCard);

            // Column 1: Attuned Rite Order (Slots 1-4)
            CardNode orderCard = BuildAttunedOrderCard(player, isRested, comfort, ctx);
            orderCard.PreferredColumn = 1;
            bento.Items.Add(orderCard);

            scroll.Children.Add(bento);
            view.Root = scroll;

            return view;
        }

        // Legacy IVikingHubTab fallback (no longer used by VikingHubDialog for IStructuredHubTab)
        public void BuildContent(RectTransform container) { }
        public void OnShow() { }
        public void OnHide() { }
        public void OnRefresh() { }
        public bool HandleBack() => false;

        private static CardNode BuildComfortReservoirCard(Player player, SE_Rested? rested, int comfort, HubViewContext ctx)
        {
            double now = RestedBuffManager.GetNow();
            int highestComfort = RestedBuffManager.GetHighestActiveComfort(player, now, out float remainingSeconds);
            int displayComfort = rested != null ? comfort : highestComfort;
            int unlockedSlots = rested != null ? AttunementManager.GetMaxSlots(comfort) : 0;

            ComfortBreakdownSnapshot liveSnapshot = ComfortBreakdownRegistry.Evaluate(player);

            StatBreakdown currentBreakdown;
            if (rested != null)
            {
                if (RestedBuffManager.TryGetTierBreakdown(player, displayComfort, out var activeSnapshot))
                {
                    currentBreakdown = BuildComfortStatBreakdown(activeSnapshot);
                }
                else if (liveSnapshot.TotalComfort == displayComfort)
                {
                    currentBreakdown = BuildComfortStatBreakdown(liveSnapshot);
                }
                else
                {
                    currentBreakdown = new StatBreakdown();
                    currentBreakdown.Entries.Add(new StatBreakdownEntry("Rest at a shelter to capture breakdown", "—", "muted"));
                }
            }
            else
            {
                currentBreakdown = BuildComfortStatBreakdown(liveSnapshot);
            }

            var card = new CardNode
            {
                Id = "ComfortReservoirCard",
                Title = "Comfort Reservoir",
                Subtitle = rested != null ? "Rested buff active" : "Not currently rested",
                HeaderBadge = rested != null ? $"Comfort {displayComfort}" : "Inactive"
            };

            card.Children.Add(new StatRowNode
            {
                Id = "ReservoirComfort",
                Label = "Current Comfort",
                Value = rested != null ? $"Comfort {displayComfort}" : $"Live {comfort} (Inactive)",
                ToneKey = rested != null ? "positive" : "muted",
                Breakdown = currentBreakdown,
                IsExpanded = ctx.IsExpanded("ReservoirComfort")
            });

            if (rested != null && liveSnapshot.InShelter && liveSnapshot.TotalComfort != displayComfort)
            {
                card.Children.Add(new StatRowNode
                {
                    Id = "ReservoirLiveComfort",
                    Label = "Nearby Comfort",
                    Value = $"Live {liveSnapshot.TotalComfort}",
                    ToneKey = liveSnapshot.TotalComfort > displayComfort ? "positive" : "muted",
                    Breakdown = BuildComfortStatBreakdown(liveSnapshot),
                    IsExpanded = ctx.IsExpanded("ReservoirLiveComfort")
                });
            }

            card.Children.Add(new StatRowNode
            {
                Id = "ReservoirTimer",
                Label = "Active Rested Timer",
                Value = rested != null && remainingSeconds > 0f ? FormatDuration(remainingSeconds) : "—",
                ToneKey = rested != null ? "positive" : "muted"
            });

            card.Children.Add(new StatRowNode
            {
                Id = "ReservoirSlots",
                Label = "Unlocked Rite Slots",
                Value = $"{unlockedSlots} / {AttunementManager.MaxStoredTrophies}",
                ToneKey = unlockedSlots > 0 ? "positive" : "muted"
            });

            var tiers = RestedBuffManager.GetTiers(player);
            var activeTiers = new List<KeyValuePair<int, ComfortTierData>>();
            foreach (var kvp in tiers)
            {
                if (kvp.Value.ExpiresAt > now)
                {
                    activeTiers.Add(kvp);
                }
            }

            if (activeTiers.Count > 0)
            {
                activeTiers.Sort((a, b) => b.Key.CompareTo(a.Key));
                for (int i = 0; i < activeTiers.Count; i++)
                {
                    int tierComfort = activeTiers[i].Key;
                    float tierRem = (float)Math.Max(0.0, activeTiers[i].Value.ExpiresAt - now);
                    bool isTop = tierComfort == highestComfort;

                    StatBreakdown? tierBreakdown = RestedBuffManager.TryGetTierBreakdown(player, tierComfort, out var tierSnapshot)
                        ? BuildComfortStatBreakdown(tierSnapshot)
                        : null;

                    card.Children.Add(new StatRowNode
                    {
                        Id = $"ReservoirTier_{tierComfort}",
                        Label = $"Stacked Comfort {tierComfort}",
                        SingleSource = isTop ? "Active Tier" : "Queued Step-Down",
                        Value = FormatDuration(tierRem),
                        ToneKey = isTop ? "positive" : null,
                        Breakdown = tierBreakdown,
                        IsExpanded = tierBreakdown != null && ctx.IsExpanded($"ReservoirTier_{tierComfort}")
                    });
                }
            }

            return card;
        }

        private static CardNode BuildActiveBonusesCard(Player player, bool isRested, int comfort)
        {
            var entries = AttunementManager.GetAttunedEntries(player);
            int unlockedSlots = isRested ? AttunementManager.GetMaxSlots(comfort) : 0;
            int activeCount = Math.Min(entries.Count, unlockedSlots);

            var synergyRows = new List<StatRowNode>();
            if (isRested && activeCount >= 2)
            {
                var setCounts = new Dictionary<SetId, int>();
                for (int i = 0; i < activeCount; i++)
                {
                    if (RiteDatabase.TryGetRite(entries[i].PrefabName, out TrophyRite rite) &&
                        SetDatabase.TryGetSetForTrophy(rite.Id, out TrophySet set))
                    {
                        setCounts[set.Id] = setCounts.TryGetValue(set.Id, out int c) ? c + 1 : 1;
                    }
                }

                foreach (var kvp in setCounts)
                {
                    if (kvp.Value < 2 || !SetDatabase.TryGetSet(kvp.Key, out TrophySet set)) continue;

                    if (kvp.Value >= 2 && set.TwoPieceBonus != null)
                    {
                        synergyRows.Add(new StatRowNode
                        {
                            Id = $"SetBonus_{set.Id}_2",
                            Label = $"{set.Name} (2pc)",
                            Value = set.TwoPieceBonus,
                            ToneKey = "positive"
                        });
                    }

                    if (kvp.Value >= 3 && set.ThreePieceBonus != null)
                    {
                        synergyRows.Add(new StatRowNode
                        {
                            Id = $"SetBonus_{set.Id}_3",
                            Label = $"{set.Name} (3pc)",
                            Value = set.ThreePieceBonus,
                            ToneKey = "positive"
                        });
                    }

                    if (kvp.Value >= 4 && set.FourPieceBonus != null)
                    {
                        synergyRows.Add(new StatRowNode
                        {
                            Id = $"SetBonus_{set.Id}_4",
                            Label = $"{set.Name} (4pc)",
                            Value = set.FourPieceBonus,
                            ToneKey = "positive"
                        });
                    }
                }
            }

            var card = new CardNode
            {
                Id = "ActiveBonusesCard",
                Title = "Set Synergies",
                Subtitle = !isRested
                    ? "Rest at a shelter to activate set synergies"
                    : (synergyRows.Count > 0
                        ? $"{synergyRows.Count} active set {(synergyRows.Count == 1 ? "synergy" : "synergies")} at Comfort {comfort}"
                        : "Attune 2+ trophies from the same set"),
                HeaderBadge = !isRested
                    ? "Not Rested"
                    : (synergyRows.Count > 0 ? $"{synergyRows.Count} Active" : "None")
            };

            if (!isRested)
            {
                card.Children.Add(new TextNode("Set synergies are dormant while not Rested.", TextStyle.Muted));
                return card;
            }

            if (synergyRows.Count == 0)
            {
                card.Children.Add(new TextNode("No active set synergies", TextStyle.Muted));
                return card;
            }

            for (int i = 0; i < synergyRows.Count; i++)
            {
                card.Children.Add(synergyRows[i]);
            }

            return card;
        }

        private static CardNode BuildAttunedOrderCard(Player player, bool isRested, int comfort, HubViewContext ctx)
        {
            var entries = AttunementManager.GetAttunedEntries(player);
            int unlockedSlots = isRested ? AttunementManager.GetMaxSlots(comfort) : 0;
            bool canReorder = CanReorderRites(player);

            var container = new CardNode
            {
                Id = "AttunedRiteOrderCard",
                Title = "Attuned Rite Order",
                Subtitle = "Reorder attuned rites between slots (Shift+E an Item Stand to attune new trophies)",
                HeaderBadge = $"{entries.Count} / {AttunementManager.MaxStoredTrophies} Attuned"
            };

            if (!canReorder)
            {
                container.Children.Add(new TextNode("Rest or become Rested to reorder rites", TextStyle.Muted));
            }

            for (int i = 0; i < AttunementManager.MaxStoredTrophies; i++)
            {
                int slotIndex = i;
                int reqComfort = AttunementManager.GetRequiredComfortForSlot(slotIndex);
                float pct = PowerCalculator.GetSlotPercent(slotIndex, comfort);
                bool slotUnlocked = isRested && slotIndex < unlockedSlots && pct > 0.001f;
                string slotTitle = slotIndex == 0 ? "Slot 1 — Anchor (100%)" : $"Slot {slotIndex + 1}";

                if (slotIndex < entries.Count)
                {
                    var entry = entries[slotIndex];
                    string? iconKey = GetOrRegisterTrophyIconKey(entry.PrefabName);
                    bool hasRite = RiteDatabase.TryGetRite(entry.PrefabName, out TrophyRite rite);

                    string statusText = slotUnlocked
                        ? $"Active • {pct:0.#}%"
                        : (isRested ? $"Dormant • Requires Comfort {reqComfort}" : $"Dormant • Not Rested (Req. Comfort {reqComfort})");

                    var slotCard = new CardNode
                    {
                        Id = $"RiteSlotCard_{slotIndex}",
                        IconKey = iconKey,
                        Title = hasRite ? $"{slotTitle}: {rite.DisplayName}" : $"{slotTitle}: {entry.PrefabName}",
                        Subtitle = statusText,
                        HeaderBadge = slotUnlocked ? $"{pct:0.#}%" : $"Comfort {reqComfort}+"
                    };

                    if (hasRite)
                    {
                        string? setTag = SetDatabase.TryGetSetForTrophy(rite.Id, out TrophySet set)
                            ? $"Set: {set.Name}"
                            : rite.Category;

                        slotCard.Children.Add(new StatRowNode
                        {
                            Id = $"RiteSlotEffect_{slotIndex}",
                            Label = rite.CreatureName,
                            SingleSource = setTag,
                            Value = rite.GetFormattedDescription(comfort, slotIndex),
                            ToneKey = slotUnlocked ? "positive" : "muted"
                        });
                    }

                    if (canReorder)
                    {
                        bool canMoveUp = slotIndex > 0;
                        bool canMoveDown = slotIndex < entries.Count - 1;

                        ButtonNode? moveUpBtn = canMoveUp
                            ? new ButtonNode("Move Up", isPrimary: false)
                            {
                                Id = $"RiteMoveUp_{slotIndex}",
                                OnClick = () =>
                                {
                                    if (AttunementManager.SwapSlots(player, slotIndex, slotIndex - 1))
                                    {
                                        ctx.RequestRebuild();
                                    }
                                }
                            }
                            : null;

                        ButtonNode? moveDownBtn = canMoveDown
                            ? new ButtonNode("Move Down", isPrimary: false)
                            {
                                Id = $"RiteMoveDown_{slotIndex}",
                                OnClick = () =>
                                {
                                    if (AttunementManager.SwapSlots(player, slotIndex, slotIndex + 1))
                                    {
                                        ctx.RequestRebuild();
                                    }
                                }
                            }
                            : null;

                        if (moveUpBtn != null && moveDownBtn != null)
                        {
                            slotCard.Children.Add(new SplitPaneNode
                            {
                                Id = $"RiteSlotActions_{slotIndex}",
                                Horizontal = true,
                                SplitRatio = 0.5f,
                                First = moveUpBtn,
                                Second = moveDownBtn
                            });
                        }
                        else if (moveUpBtn != null)
                        {
                            slotCard.Children.Add(moveUpBtn);
                        }
                        else if (moveDownBtn != null)
                        {
                            slotCard.Children.Add(moveDownBtn);
                        }
                    }

                    container.Children.Add(slotCard);
                }
                else
                {
                    var emptyCard = new CardNode
                    {
                        Id = $"RiteSlotCard_{slotIndex}",
                        Title = slotTitle,
                        Subtitle = slotUnlocked
                            ? $"Unlocked • {pct:0.#}% Power"
                            : $"Locked • Requires Comfort {reqComfort}",
                        HeaderBadge = slotUnlocked ? "Open" : $"Comfort {reqComfort}+"
                    };

                    emptyCard.Children.Add(new TextNode(
                        "Empty Slot — Shift+E a mounted trophy to attune",
                        TextStyle.Muted));

                    container.Children.Add(emptyCard);
                }
            }

            return container;
        }

        private static bool CanReorderRites(Player player)
        {
            var seMan = player.GetSEMan();
            if (seMan == null) return false;
            return seMan.HaveStatusEffect(SEMan.s_statusEffectRested) ||
                   seMan.HaveStatusEffect(SEMan.s_statusEffectResting);
        }

        private static SE_Rested? GetRestedEffect(Player player)
        {
            return player.GetSEMan()?.GetStatusEffect(StringExtensionMethods.GetStableHashCode("Rested")) as SE_Rested;
        }

        private static int ResolveDisplayComfort(Player player, SE_Rested? rested)
        {
            if (rested != null)
            {
                int active = SERestedPatch.GetComfortLevel(rested);
                if (active > 0) return active;
            }

            int live = SE_Rested.CalculateComfortLevel(player.InShelter(), player.transform.position);
            return Math.Max(1, live);
        }

        private static string? GetFirstActiveSetName(List<AttunedEntry> entries, int activeCount)
        {
            if (activeCount < 2) return null;

            var counts = new Dictionary<SetId, int>();
            for (int i = 0; i < activeCount; i++)
            {
                if (RiteDatabase.TryGetRite(entries[i].PrefabName, out TrophyRite rite) &&
                    SetDatabase.TryGetSetForTrophy(rite.Id, out TrophySet set))
                {
                    int next = counts.TryGetValue(set.Id, out int c) ? c + 1 : 1;
                    counts[set.Id] = next;
                    if (next >= 2)
                    {
                        return set.Name;
                    }
                }
            }

            return null;
        }

        private static string? GetOrRegisterTrophyIconKey(string prefabName)
        {
            if (string.IsNullOrWhiteSpace(prefabName)) return null;

            string key = $"rr_trophy_{prefabName}";
            if (HubSpriteAtlas.GetIcon(key) != null)
            {
                return key;
            }

            if (ObjectDB.instance == null) return null;

            GameObject? prefab = ObjectDB.instance.GetItemPrefab(prefabName);
            Sprite? icon = prefab?.GetComponent<ItemDrop>()?.m_itemData?.GetIcon();
            if (icon == null) return null;

            HubSpriteAtlas.RegisterExternalSprite(key, icon);
            return key;
        }

        private static StatBreakdown BuildComfortStatBreakdown(ComfortBreakdownSnapshot snapshot)
        {
            var bd = new StatBreakdown();
            bd.Entries.Add(new StatBreakdownEntry("Scope", snapshot.SourceLabel, "muted"));
            bd.Entries.Add(new StatBreakdownEntry("Base Comfort", "+1", "flat"));

            if (snapshot.InShelter)
            {
                bd.Entries.Add(new StatBreakdownEntry("Shelter", "+1", "positive"));
            }

            for (int i = 0; i < snapshot.Pieces.Count; i++)
            {
                ComfortSourceEntry piece = snapshot.Pieces[i];
                string label = !string.IsNullOrEmpty(piece.Group) &&
                               !string.Equals(piece.Group, "None", StringComparison.OrdinalIgnoreCase)
                    ? $"{piece.Name} ({piece.Group})"
                    : piece.Name;

                bd.Entries.Add(new StatBreakdownEntry(label, $"+{piece.Comfort}", "positive"));
            }

            if (snapshot.Pieces.Count == 0)
            {
                bd.Entries.Add(new StatBreakdownEntry("No comfort pieces contributing", "+0", "muted"));
            }

            if (snapshot.RedundantPieceCount > 0)
            {
                bd.Entries.Add(new StatBreakdownEntry(
                    "Redundant pieces (same group/type)",
                    $"{snapshot.RedundantPieceCount} omitted",
                    "muted"));
            }

            return bd;
        }

        private static string FormatDuration(float seconds)
        {
            int totalSeconds = Mathf.Max(0, Mathf.FloorToInt(seconds));
            int mins = totalSeconds / 60;
            int secs = totalSeconds % 60;
            return mins > 0 ? $"{mins}m {secs:D2}s" : $"{secs}s";
        }
    }
}
