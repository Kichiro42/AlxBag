using SphereBag.Core;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using Lumina.Excel;
using Lumina.Excel.Sheets;

namespace SphereBag.Services;

/// <summary>Caches localized sheet data and reads live amounts on the framework thread when requested.</summary>
internal sealed unsafe class GameCurrencyService(IDataManager data, IClientState client, IPlayerState player, IPluginLog log)
{
    private CurrencyCatalog? catalog;
    private long retryCatalogAt;

    internal CurrencyCatalog GetCatalog()
    {
        if (catalog is not null && retryCatalogAt == 0) return catalog;
        var now = Environment.TickCount64;
        if (now < retryCatalogAt) return catalog ?? CurrencyCatalog.Empty;
        retryCatalogAt = now + 30_000;

        var items = ReadSheet<Item>();
        if (items is null) return catalog ?? CurrencyCatalog.Empty;
        var tomestoneItems = ReadSheet<TomestonesItem>();
        var tomestoneRoles = ReadSheet<Tomestones>();
        var tribes = ReadSheet<BeastTribe>();
        var expansions = ReadSheet<ExVersion>();

        try
        {
            catalog = CurrencySheets.Build(items, tomestoneItems, tomestoneRoles, tribes, expansions);
        }
        catch (Exception ex)
        {
            log.Debug("SphereBag currency catalog could not be read ({Reason}).", ex.Message);
            return catalog ?? CurrencyCatalog.Empty;
        }
        if (tomestoneItems is not null && tomestoneRoles is not null && tribes is not null && expansions is not null)
            retryCatalogAt = 0;
        return catalog;
    }

    internal IReadOnlyList<CurrencyReading> GetSelected(IEnumerable<uint> selection) =>
        GetCatalog().ResolveSelection(selection).Select(Read).Where(CurrencyCatalog.IsSelectable).ToArray();

    internal IReadOnlyList<CurrencyReading> GetAvailable() =>
        GetCatalog().Definitions.Select(Read).Where(CurrencyCatalog.IsSelectable).ToArray();

    private ExcelSheet<T>? ReadSheet<T>() where T : struct, IExcelRow<T>
    {
        try
        {
            return data.GetExcelSheet<T>();
        }
        catch (Exception ex)
        {
            log.Debug("SphereBag currency sheet {Sheet} unavailable ({Reason}).", typeof(T).Name, ex.Message);
            return null;
        }
    }

    private CurrencyReading Read(CurrencyDefinition definition) => new(definition, ReadBalance(definition));

    private CurrencyBalance? ReadBalance(CurrencyDefinition definition)
    {
        if (!client.IsLoggedIn || !player.IsLoaded || player.ContentId == 0) return null;
        var inventory = InventoryManager.Instance();
        if (inventory == null) return null;

        var itemId = definition.ItemId;
        var currencies = CurrencyManager.Instance();
        var tracked = currencies != null && currencies->HasItem(itemId);
        // Retired tomestones can share a currency slot with newer ones. Require an exact tracked ID.
        if (definition.Availability == CurrencyAvailability.ExistingBalanceOnly && !tracked)
            return null;

        if (definition.Id == CurrencyIds.CurrentLimitedTomestone)
        {
            var acquired = inventory->GetWeeklyAcquiredTomestoneCount();
            var limit = InventoryManager.GetLimitedTomestoneWeeklyLimit();
            return new CurrencyBalance(inventory->GetTomestoneCount(itemId), WeeklyAcquired: acquired >= 0 ? (uint)acquired : null,
                WeeklyLimit: limit > 0 ? (uint)limit : null);
        }

        if (itemId is >= 20 and <= 22)
        {
            var company = (byte)(itemId - 19);
            var maxSeals = inventory->GetMaxCompanySeals(company);
            return new CurrencyBalance(inventory->GetCompanySeals(company), maxSeals > 0 ? maxSeals : null);
        }

        if (tracked)
        {
            var cap = currencies->GetItemMaxCount(itemId);
            return new CurrencyBalance(currencies->GetItemCount(itemId), cap > 0 ? cap : null);
        }

        var amount = itemId switch
        {
            CurrencyIds.Gil => inventory->GetGil(),
            25 => inventory->GetWolfMarks(),
            27 => inventory->GetAlliedSeals(),
            _ when definition.IsTomestone => inventory->GetTomestoneCount(itemId),
            _ => (uint)Math.Max(0, inventory->GetInventoryItemCount(itemId)),
        };
        return new CurrencyBalance(amount);
    }
}
