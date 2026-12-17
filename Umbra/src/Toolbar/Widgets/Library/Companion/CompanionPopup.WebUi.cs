using Item = Lumina.Excel.Sheets.Item;
using Umbra.WebUi.Popups;

namespace Umbra.Widgets;

/// <summary>
/// WebUI version: the companion as data (views/CompanionView.tsx), read from the companion manager. Clicks run
/// the same calls as the classic buttons.
/// </summary>
internal sealed partial class CompanionPopup
{
    internal override bool HasWebUi => true;

    private static readonly uint[] StanceIds = [3, 4, 5, 6, 7];

    private static readonly CompanionFood[] FoodOrder = [
        CompanionFood.CurielRoot, CompanionFood.SylkisBud, CompanionFood.MimettGourd, CompanionFood.Tantalplant, CompanionFood.PahsanaFruit,
    ];

    /// <summary>Food icon and tooltip (name and the description's last line), read once.</summary>
    private readonly Dictionary<CompanionFood, (uint Icon, string Tooltip)?> _foodInfo = [];

    internal override PopupBody BuildWebUiBody(Dictionary<string, Action> clicks)
    {
        List<CompanionButton> stances = [];
        foreach (uint id in StanceIds) {
            uint stance = id;
            bool usable = Companion.CanSetStance(stance);
            if (usable) clicks[$"stance:{stance}"] = () => Companion.SetStance(stance);
            stances.Add(new($"stance:{stance}", Companion.GetStanceIcon(stance), Companion.GetStanceName(stance), stance == Companion.ActiveCommand, usable));
        }

        List<CompanionButton>? foods = null;
        if (ShowFoodButtons) {
            foods = [];
            foreach (CompanionFood food in FoodOrder) {
                if (GetFoodInfo(food) is not { } foodInfo) continue;

                CompanionFood type  = food;
                int           count = Player.GetItemCount((uint)food);
                if (count > 0) {
                    clicks[$"food:{(uint)food}"] = () => {
                        if (Companion.HasCompanionFood(type)) Companion.UseCompanionFood(type);
                    };
                }

                foods.Add(new($"food:{(uint)food}", foodInfo.Icon, foodInfo.Tooltip, false, count > 0, count));
            }
        }

        bool canSummon = Companion.CanSummon();
        clicks["info"]    = Companion.OpenWindow;
        clicks["dismiss"] = Companion.Dismiss;
        if (canSummon) clicks["feed"] = Companion.Summon;

        string? info = Companion.Level < 20
            ? I18N.Translate("Widget.Companion.Info", Companion.Level, $"{Companion.CurrentXp / (float)Companion.RequiredXp:P0}")
            : null;

        return new(Companion: new(
            Companion.CompanionName,
            info,
            Companion.TimeLeftString,
            stances,
            foods,
            [
                new("info", I18N.Translate("Widget.Companion.InfoWindow"), false),
                new("feed", I18N.Translate("Widget.Companion.Feed"), !canSummon),
                new("dismiss", I18N.Translate("Widget.Companion.Withdraw"), false),
            ]
        ));
    }

    private (uint Icon, string Tooltip)? GetFoodInfo(CompanionFood food)
    {
        if (_foodInfo.TryGetValue(food, out var cached)) return cached;

        Item? item = DataManager.GetExcelSheet<Item>().FindRow((uint)food);
        (uint, string)? info = item is { } row
            ? (row.Icon, $"{row.Name.ExtractText()}\n\n{row.Description.ExtractText().Split("\n").LastOrDefault() ?? ""}")
            : null;

        _foodInfo[food] = info;
        return info;
    }
}
