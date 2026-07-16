using System.Collections.ObjectModel;
using System.Windows.Input;
using Microsoft.Kiota.Abstractions.Serialization;
using WarehousePlatform.Maui.Mvvm;
using WarehousePlatform.Maui.Services;
using WarehousePlatform.Sdk.Client;
using WarehousePlatform.Sdk.Models;

namespace WarehousePlatform.Maui.ViewModels;

/// <summary>
/// The prototype view-model: thin SDK reads (dashboard/items/stock) and one write (receive) with a
/// bounded offline queue that flushes once on reconnect. No inventory logic — the server is
/// authoritative. Bilingual via the <c>this[key]</c> indexer; <see cref="FlowDirection"/> flips RTL.
/// </summary>
public sealed class MainViewModel : ObservableObject
{
    private readonly MauiApiClientProvider _api;
    private readonly SecureTokenStore _tokens;
    private readonly PendingQueue _queue;

    public MainViewModel(MauiApiClientProvider api, SecureTokenStore tokens, PendingQueue queue)
    {
        _api = api;
        _tokens = tokens;
        _queue = queue;

        LoadDashboardCommand = new Command(async () => await LoadDashboardAsync());
        LoadItemsCommand = new Command(async () => await LoadItemsAsync());
        LoadStockCommand = new Command(async () => await LoadStockAsync());
        ReceiveCommand = new Command(async () => await ReceiveAsync());
        ToggleLanguageCommand = new Command(() => Culture = UiStrings.IsRtl(Culture) ? UiStrings.English : UiStrings.Arabic);
        SignInCommand = new Command(async () => await SignInAsync());
        SignOutCommand = new Command(() => { _tokens.Clear(); IsSignedIn = false; Status = ""; });

        Connectivity.Current.ConnectivityChanged += async (_, e) =>
        {
            Connected = e.NetworkAccess == NetworkAccess.Internet;
            if (Connected) await FlushAsync();
        };
        Connected = Connectivity.Current.NetworkAccess == NetworkAccess.Internet;
    }

    // ---- Localization ----
    private string _culture = UiStrings.English;
    public string Culture
    {
        get => _culture;
        set { if (Set(ref _culture, value)) { OnPropertyChanged("Item[]"); OnPropertyChanged(nameof(FlowDirection)); } }
    }
    public string this[string key] => UiStrings.Get(key, _culture);
    public FlowDirection FlowDirection => UiStrings.IsRtl(_culture) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

    // ---- State ----
    private bool _connected;
    public bool Connected { get => _connected; set { if (Set(ref _connected, value)) OnPropertyChanged(nameof(ConnectionText)); } }
    public string ConnectionText => this[Connected ? "Connected" : "Disconnected"];

    private string _status = "";
    public string Status { get => _status; set => Set(ref _status, value); }

    private string _dashboard = "";
    public string Dashboard { get => _dashboard; set => Set(ref _dashboard, value); }

    public ObservableCollection<ItemListResponse> Items { get; } = [];
    public ObservableCollection<BalanceSnapshot> Balances { get; } = [];

    public int QueueDepth => _queue.Count;

    // ---- Receive form ----
    public string ReceiveWarehouseId { get; set; } = "";
    public string ReceiveItemId { get; set; } = "";
    public string ReceiveLocationId { get; set; } = "";
    public string ReceiveQuantity { get; set; } = "";

    // ---- Commands ----
    public ICommand LoadDashboardCommand { get; }
    public ICommand LoadItemsCommand { get; }
    public ICommand LoadStockCommand { get; }
    public ICommand ReceiveCommand { get; }
    public ICommand ToggleLanguageCommand { get; }
    public ICommand SignInCommand { get; }
    public ICommand SignOutCommand { get; }

    // ---- Login ----
    private bool _isSignedIn;
    public bool IsSignedIn { get => _isSignedIn; set { if (Set(ref _isSignedIn, value)) OnPropertyChanged(nameof(IsSignedOut)); } }
    public bool IsSignedOut => !IsSignedIn;
    public string Username { get; set; } = "admin";
    public string Password { get; set; } = "";

    private async Task SignInAsync()
    {
        try
        {
            var result = await PilotAuth.LoginAsync(_api.BaseUrl, Username, Password);
            if (result is null) { Status = this["LoginFailed"]; return; }
            await _tokens.SaveAsync(result.AccessToken);
            IsSignedIn = true;
            Status = this["Connected"];
        }
        catch (Exception ex) { Status = ex.Message; }
    }

    // ---- Behaviour ----
    private async Task LoadDashboardAsync()
    {
        try
        {
            var stream = await _api.Create().Api.V1.Dashboard.Summary.GetAsync();
            var d = await ApiReads.ReadAsync<DashboardInfo>(stream);
            Dashboard = d is null ? "" :
                $"{this["TotalOnHand"]}: {d.TotalOnHand}  |  {this["BelowMin"]}: {d.BelowMinItems}";
        }
        catch (WarehouseApiException ex) { Status = ex.IsAuthFailure ? this["NotAuthorized"] : ex.Message; }
        catch (Exception ex) { Status = ex.Message; }
    }

    private async Task LoadItemsAsync()
    {
        try
        {
            var list = await _api.Create().Api.V1.Items.GetAsync(rc => rc.QueryParameters.PageSize = "50");
            Items.Clear();
            foreach (var i in list ?? []) Items.Add(i);
        }
        catch (WarehouseApiException ex) { Status = ex.IsAuthFailure ? this["NotAuthorized"] : ex.Message; }
        catch (Exception ex) { Status = ex.Message; }
    }

    private async Task LoadStockAsync()
    {
        try
        {
            var list = await _api.Create().Api.V1.Inventory.Balances.GetAsync();
            Balances.Clear();
            foreach (var b in list ?? []) Balances.Add(b);
        }
        catch (WarehouseApiException ex) { Status = ex.IsAuthFailure ? this["NotAuthorized"] : ex.Message; }
        catch (Exception ex) { Status = ex.Message; }
    }

    private async Task ReceiveAsync()
    {
        if (!Guid.TryParse(ReceiveWarehouseId, out var wid) ||
            !Guid.TryParse(ReceiveItemId, out var iid) ||
            !decimal.TryParse(ReceiveQuantity, out var qty))
        {
            Status = "Enter valid Warehouse/Item GUIDs and a numeric quantity.";
            return;
        }
        Guid.TryParse(ReceiveLocationId, out var lid);
        var op = new PendingReceive(wid, iid, lid == Guid.Empty ? null : lid, qty, Guid.NewGuid().ToString());

        if (Connected)
        {
            await SubmitAsync(op);
            Status = this["ReceivePosted"];
        }
        else if (_queue.TryEnqueue(op))
        {
            Status = this["Queued"];
            OnPropertyChanged(nameof(QueueDepth));
        }
        else
        {
            Status = "Offline queue is full.";
        }
    }

    /// <summary>Submit every queued op exactly once (idempotency key reused → server dedupes).</summary>
    private async Task FlushAsync()
    {
        foreach (var op in _queue.Items)
        {
            try
            {
                await SubmitAsync(op);
                _queue.Remove(op.IdempotencyKey);
            }
            catch (WarehouseApiException) { /* keep queued; retry on next reconnect */ break; }
            catch (HttpRequestException) { break; }
        }
        OnPropertyChanged(nameof(QueueDepth));
    }

    private async Task SubmitAsync(PendingReceive op)
    {
        var client = _api.Create();
        var body = new CreateReceiptRequest
        {
            WarehouseId = op.WarehouseId,
            ReceivingLocationId = op.LocationId,
            Lines = [new CreateReceiptLine { ItemId = op.ItemId, Quantity = new UntypedDouble((double)op.Quantity) }]
        };
        var created = await client.Api.V1.Inbound.Receipts.PostAsync(body,
            rc => rc.Headers.Add("Idempotency-Key", op.IdempotencyKey));
        var receipt = await ApiReads.ReadAsync<CreatedRef>(created);
        if (receipt is not null)
            await client.Api.V1.Inbound.Receipts[receipt.Id].PostPath.PostAsync(
                rc => rc.Headers.Add("Idempotency-Key", op.IdempotencyKey + ":post"));
    }
}
