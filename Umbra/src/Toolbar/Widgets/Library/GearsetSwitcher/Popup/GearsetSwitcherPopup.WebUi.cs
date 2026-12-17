using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using Umbra.WebUi.Popups;

namespace Umbra.Widgets.Popup;

/// <summary>
/// WebUI version: the popup window draws the gearsets from this snapshot (views/PopupView.tsx), built straight from
/// the gearset repository with the same filters, groups and columns as the classic nodes. No Una nodes are created,
/// which is most of the classic popup's cost when it opens.
/// </summary>
internal sealed partial class GearsetSwitcherPopup
{
    internal override bool HasWebUi => true;

    private static readonly GearsetCategory[] WebUiCategories = [
        GearsetCategory.Tank, GearsetCategory.Healer, GearsetCategory.Melee, GearsetCategory.Ranged,
        GearsetCategory.Caster, GearsetCategory.Crafter, GearsetCategory.Gatherer,
    ];

    private static readonly string[] WebUiColumns = ["LeftColumn", "MiddleColumn", "RightColumn"];

    internal override PopupBody BuildWebUiBody(Dictionary<string, Action> clicks)
    {
        Gearset? current = GearsetRepository.CurrentGearset;

        Dictionary<GearsetCategory, List<Gearset>> byCategory = [];
        foreach (Gearset gearset in GearsetRepository.GetGearsets()) {
            if (!gearset.IsValid || gearset.Category == GearsetCategory.None || !PassesPrefixFilter(gearset)) continue;
            if (!byCategory.TryGetValue(gearset.Category, out var list)) byCategory[gearset.Category] = list = [];
            list.Add(gearset);
        }

        List<GearsetColumn> columns = [];
        foreach (string columnId in WebUiColumns) {
            List<(int Sort, int Order, GearsetGroup Group)> groups = [];

            for (int order = 0; order < WebUiCategories.Length; order++) {
                GearsetCategory category = WebUiCategories[order];
                var (enabled, showTitle, location, sortIndex, maxChildren, title) = GroupConfig(category);
                if (!enabled || location != columnId || !byCategory.TryGetValue(category, out var sets)) continue;

                List<GearsetButton> items = [];
                foreach (Gearset gearset in sets.OrderBy(g => g.Id)) {
                    ushort id = gearset.Id;
                    string path = $"gs:{id}";
                    clicks[path] = () => {
                        GearsetRepository.EquipGearset(id);
                        Close();
                    };
                    items.Add(BuildWebUiButton(gearset, path, current));
                }

                groups.Add((sortIndex, order, new GearsetGroup(RoleKey(category), showTitle ? title : null, maxChildren, items)));
            }

            if (groups.Count == 0) continue;
            columns.Add(new(groups.OrderBy(g => g.Sort).ThenBy(g => g.Order).Select(g => g.Group).ToList()));
        }

        GearsetHeader? header = _showHeader && current is not null ? BuildWebUiHeader(current, clicks) : null;

        return new(Gearsets: new(
            header,
            current is null ? null : RoleKey(current.Category),
            _showGradientBackground,
            _showGradientButtons,
            _gradientButtonType,
            _enableRoleScrolling,
            _buttonWidth,
            _buttonHeight,
            columns
        ));
    }

    private GearsetButton BuildWebUiButton(Gearset gearset, string path, Gearset? current)
    {
        var jobInfo = Player.GetJobInfo(gearset.JobId);

        return new(
            path,
            RoleKey(gearset.Category),
            WebUiIcon(_buttonIconType, gearset),
            GetGearsetName(gearset),
            GearsetSwitcherInfoDisplayProvider.GetInfoText(GearsetSwitcherInfoDisplayType.JobLevel, gearset, false),
            $"{gearset.ItemLevel}",
            current?.Id == gearset.Id,
            jobInfo.IsMaxLevel,
            _showCrafterMeister && jobInfo.IsMeister,
            gearset.IsMaxLevel ? null : jobInfo.XpPercent / 100f
        );
    }

    private GearsetHeader BuildWebUiHeader(Gearset current, Dictionary<string, Action> clicks)
    {
        bool canRandom = GearsetRepository.CanEquipRandomJob();

        GearsetHeaderButton Button(string id, int partsId, int partId, string tooltipKey, bool disabled = false)
        {
            string path = $"hdr:{id}";
            if (!disabled) clicks[path] = () => OnWebUiHeaderButton(id);
            return new(path, new("uld", 0, $"ui/uld/Character:{partsId}:{partId}"), I18N.Translate(tooltipKey), disabled);
        }

        return new(
            WebUiIcon(_headerIconType, current),
            GetGearsetName(current),
            GearsetSwitcherInfoDisplayProvider.GetInfoText(GearsetSwitcherInfoDisplayType.JobLevel, current, true),
            $"{current.ItemLevel}",
            [
                Button("BestInSlot", 13, 2, "Widget.GearsetSwitcher.EquipRecommendedGear"),
                Button("OpenGlam", 13, 3, "Widget.GearsetSwitcher.ContextMenu.LinkGlamourPlate"),
                Button("Update", 15, 4, "Widget.GearsetSwitcher.UpdateGearset"),
                Button("Duplicate", 15, 8, "Widget.GearsetSwitcher.CreateGearset"),
                Button("RandomJob", 15, 3, canRandom ? "Widget.GearsetSwitcher.RandomJob" : "Widget.GearsetSwitcher.RandomJobDisabled", !canRandom),
            ]
        );
    }

    /// <summary>Same actions as the classic header buttons (<see cref="OnHeaderButtonClicked"/>).</summary>
    private unsafe void OnWebUiHeaderButton(string id)
    {
        switch (id) {
            case "BestInSlot":
                AgentModule.Instance()->GetAgentByInternalId(AgentId.RecommendEquip)->Show();
                Close();
                break;
            case "OpenGlam":
                Player.UseGeneralAction(25); // Glamour Plate.
                break;
            case "Update":
                GearsetRepository.UpdateEquippedGearset();
                break;
            case "Duplicate":
                GearsetRepository.DuplicateEquippedGearset();
                break;
            case "RandomJob":
                GearsetRepository.EquipRandomJob();
                break;
        }
    }

    /// <summary>The classic context menu's entries for one gearset; clicks run the same entry handlers.</summary>
    internal override IReadOnlyList<MenuEntry>? BuildWebUiContext(string path, Dictionary<string, Action> clicks)
    {
        if (!path.StartsWith("gs:", StringComparison.Ordinal) || !ushort.TryParse(path[3..], out ushort id)) return null;

        Gearset? gearset = GearsetRepository.GetGearsets().FirstOrDefault(g => g.Id == id && g.IsValid);
        if (gearset is null || ContextMenu is null) return null;

        UpdateContextMenuFor(gearset);

        List<MenuEntry> entries = [];
        foreach (string entryId in (string[])["LinkGlam", "UnlinkGlam", "EditBanner", "MoveUp", "MoveDown", "Rename", "Delete"]) {
            ContextMenuEntry? entry = ContextMenu.GetEntry(entryId);
            if (entry is null || !entry.IsVisible) continue;

            string entryPath = $"ctx:{id}:{entryId}";
            if (!entry.IsDisabled && entry.OnClick is { } onClick) clicks[entryPath] = onClick;

            entries.Add(new(
                "button",
                entryPath,
                Label: entry.Label.ExtractText(),
                Icon: entry.IconId is { } iconId and > 0 ? new MenuIcon("gameIcon", iconId) : null,
                Disabled: entry.IsDisabled ? true : null
            ));
        }

        return entries;
    }

    private MenuIcon? WebUiIcon(JobIconType type, Gearset gearset)
    {
        var jobInfo = Player.GetJobInfo(gearset.JobId);

        if (type == JobIconType.PixelSprites) {
            string uld = gearset.Category is GearsetCategory.Crafter or GearsetCategory.Gatherer
                ? "ui/uld/WKSScoreList"
                : "ui/uld/DeepDungeonScoreList";
            return new("uld", 0, $"{uld}:3:{jobInfo.GetUldIcon(type)}");
        }

        return jobInfo.Icons.TryGetValue(type, out uint iconId) && iconId > 0 ? new("gameIcon", iconId) : null;
    }

    /// <summary>Same rules as <see cref="OnGearsetCreatedOrUpdated"/>.</summary>
    private bool PassesPrefixFilter(Gearset gearset)
    {
        if (PrefixList.Count == 0) return true;

        bool matches = PrefixList.Any(prefix => gearset.Name.StartsWith(prefix));
        return _inverseHidePrefixLogic ? matches : !matches;
    }

    private (bool Enabled, bool ShowTitle, string Location, int SortIndex, int MaxChildren, string Title) GroupConfig(GearsetCategory category) =>
        category switch {
            GearsetCategory.Tank     => (_showTankGroup, _showTankGroupTitle, _tankGroupLocation, _tankGroupSortIndex, _tankGroupMaxChildren, I18N.Translate("Widget.GearsetSwitcher.Role.Tank")),
            GearsetCategory.Healer   => (_showHealerGroup, _showHealerGroupTitle, _healerGroupLocation, _healerGroupSortIndex, _healerGroupMaxChildren, I18N.Translate("Widget.GearsetSwitcher.Role.Healer")),
            GearsetCategory.Melee    => (_showMeleeGroup, _showMeleeGroupTitle, _meleeGroupLocation, _meleeGroupSortIndex, _meleeGroupMaxChildren, I18N.Translate("Widget.GearsetSwitcher.Role.Melee")),
            GearsetCategory.Ranged   => (_showRangedGroup, _showRangedGroupTitle, _rangedGroupLocation, _rangedGroupSortIndex, _rangedGroupMaxChildren, I18N.Translate("Widget.GearsetSwitcher.Role.PhysicalRanged")),
            GearsetCategory.Caster   => (_showCasterGroup, _showCasterGroupTitle, _casterGroupLocation, _casterGroupSortIndex, _casterGroupMaxChildren, I18N.Translate("Widget.GearsetSwitcher.Role.MagicalRanged")),
            GearsetCategory.Crafter  => (_showCrafterGroup, _showCrafterGroupTitle, _crafterGroupLocation, _crafterGroupSortIndex, _crafterGroupMaxChildren, I18N.Translate("Widget.GearsetSwitcher.Role.Crafter")),
            GearsetCategory.Gatherer => (_showGathererGroup, _showGathererGroupTitle, _gathererGroupLocation, _gathererGroupSortIndex, _gathererGroupMaxChildren, I18N.Translate("Widget.GearsetSwitcher.Role.Gatherer")),
            _                        => (false, false, "", 0, 0, ""),
        };

    private static string RoleKey(GearsetCategory category) => category switch {
        GearsetCategory.Tank     => "tank",
        GearsetCategory.Healer   => "healer",
        GearsetCategory.Melee    => "melee",
        GearsetCategory.Ranged   => "ranged",
        GearsetCategory.Caster   => "caster",
        GearsetCategory.Crafter  => "crafter",
        GearsetCategory.Gatherer => "gatherer",
        _                        => "none",
    };
}
