using System.Collections.ObjectModel;
using System.Windows;
using Microsoft.Kiota.Abstractions.Serialization;
using WarehousePlatform.Sdk;
using WarehousePlatform.Sdk.Client;
using WarehousePlatform.Sdk.Models;
using WarehousePlatform.Wpf.Mvvm;
using WarehousePlatform.Wpf.Services;

namespace WarehousePlatform.Wpf.ViewModels;

/// <summary>
/// The single prototype view-model: OIDC sign-in (token to DPAPI), thin SDK reads (dashboard,
/// items, stock) and one write (receive). Holds NO inventory logic — every rule is the server's.
/// Bilingual via the <c>this[key]</c> indexer bound in XAML; <see cref="FlowDirection"/> flips RTL.
/// </summary>
public sealed class MainViewModel : ObservableObject
{
    private readonly WpfConfig _config = new();
    private readonly DpapiTokenStore _tokens = new();

    public MainViewModel()
    {
        SignInCommand = new RelayCommand(SignInAsync, () => !IsSignedIn);
        SignOutCommand = new RelayCommand(() => { _tokens.Clear(); IsSignedIn = false; return Task.CompletedTask; });
        LoadDashboardCommand = new RelayCommand(LoadDashboardAsync);
        LoadItemsCommand = new RelayCommand(LoadItemsAsync);
        LoadStockCommand = new RelayCommand(LoadStockAsync);
        ReceiveCommand = new RelayCommand(ReceiveAsync);
        ToggleLanguageCommand = new RelayCommand(() => { Culture = UiStrings.IsRtl(Culture) ? UiStrings.English : UiStrings.Arabic; return Task.CompletedTask; });
        IsSignedIn = _tokens.Load() is not null;
    }

    // ---- Localization ----------------------------------------------------
    private string _culture = UiStrings.English;
    public string Culture
    {
        get => _culture;
        set { if (Set(ref _culture, value)) { OnPropertyChanged("Item[]"); OnPropertyChanged(nameof(FlowDirection)); } }
    }
    public string this[string key] => UiStrings.Get(key, _culture);
    public FlowDirection FlowDirection => UiStrings.IsRtl(_culture) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

    // ---- State -----------------------------------------------------------
    private bool _isSignedIn;
    public bool IsSignedIn { get => _isSignedIn; set { if (Set(ref _isSignedIn, value)) { OnPropertyChanged(nameof(IsSignedOut)); (SignInCommand as RelayCommand)?.RaiseCanExecuteChanged(); } } }
    public bool IsSignedOut => !IsSignedIn;

    private bool _connected;
    public bool Connected { get => _connected; set => Set(ref _connected, value); }

    private string _status = "";
    public string Status { get => _status; set => Set(ref _status, value); }

    public ObservableCollection<ItemListResponse> Items { get; } = [];
    public ObservableCollection<BalanceSnapshot> Balances { get; } = [];

    private string _dashboard = "";
    public string Dashboard { get => _dashboard; set => Set(ref _dashboard, value); }

    // ---- Receive form ----------------------------------------------------
    public string ReceiveWarehouseId { get; set; } = "";
    public string ReceiveItemId { get; set; } = "";
    public string ReceiveLocationId { get; set; } = "";
    public string ReceiveQuantity { get; set; } = "";

    // ---- Commands --------------------------------------------------------
    public RelayCommand SignInCommand { get; }
    public RelayCommand SignOutCommand { get; }
    public RelayCommand LoadDashboardCommand { get; }
    public RelayCommand LoadItemsCommand { get; }
    public RelayCommand LoadStockCommand { get; }
    public RelayCommand ReceiveCommand { get; }
    public RelayCommand ToggleLanguageCommand { get; }

    // ---- Behaviour -------------------------------------------------------
    private WarehouseApiClient Client() =>
        WarehouseApiClientFactory.Create(_config.ApiBaseUrl, _ => Task.FromResult(_tokens.Load()));

    // Login credentials (bound in the UI). Default username for the pilot is "admin".
    public string Username { get; set; } = "admin";
    public string Password { get; set; } = "";

    private async Task SignInAsync()
    {
        try
        {
            var result = await PilotAuth.LoginAsync(_config.ApiBaseUrl, Username, Password);
            if (result is null) { Status = this["LoginFailed"]; return; }
            _tokens.Save(result.AccessToken);   // DPAPI-encrypted, never plaintext
            IsSignedIn = true;
            Connected = true;
            Status = this["Connected"];
        }
        catch (Exception ex) { Status = ex.Message; }
    }

    private async Task LoadDashboardAsync()
    {
        try
        {
            var stream = await Client().Api.V1.Dashboard.Summary.GetAsync();
            var d = await ApiReads.ReadAsync<DashboardInfo>(stream);
            Dashboard = d is null ? "" :
                $"{this["TotalOnHand"]}: {d.TotalOnHand}  |  {this["LedgerEntries"]}: {d.LedgerEntries}  |  {this["BelowMin"]}: {d.BelowMinItems}";
        }
        catch (WarehouseApiException ex) { Status = ex.IsAuthFailure ? this["NotAuthorized"] : ex.Message; }
        catch (Exception ex) { Status = ex.Message; }
    }

    private async Task LoadItemsAsync()
    {
        try
        {
            var list = await Client().Api.V1.Items.GetAsync(rc => rc.QueryParameters.PageSize = "50");
            Items.Clear();
            foreach (var i in list ?? []) Items.Add(i);
            Status = $"{Items.Count} {this["Items"]}";
        }
        catch (WarehouseApiException ex) { Status = ex.IsAuthFailure ? this["NotAuthorized"] : ex.Message; }
        catch (Exception ex) { Status = ex.Message; }
    }

    private async Task LoadStockAsync()
    {
        try
        {
            var list = await Client().Api.V1.Inventory.Balances.GetAsync();
            Balances.Clear();
            foreach (var b in list ?? []) Balances.Add(b);
            Status = $"{Balances.Count} {this["Stock"]}";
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
        var key = Guid.NewGuid().ToString();
        var body = new CreateReceiptRequest
        {
            WarehouseId = wid,
            ReceivingLocationId = lid == Guid.Empty ? null : lid,
            Lines = [new CreateReceiptLine { ItemId = iid, Quantity = new UntypedDouble((double)qty) }]
        };
        try
        {
            var client = Client();
            var created = await client.Api.V1.Inbound.Receipts.PostAsync(body,
                rc => rc.Headers.Add("Idempotency-Key", key));
            var receipt = await ApiReads.ReadAsync<CreatedRef>(created);
            if (receipt is not null)
                await client.Api.V1.Inbound.Receipts[receipt.Id].PostPath.PostAsync(
                    rc => rc.Headers.Add("Idempotency-Key", key + ":post"));
            Status = this["ReceivePosted"];
        }
        catch (WarehouseApiException ex) { Status = ex.IsAuthFailure ? this["NotAuthorized"] : ex.Message; }
        catch (Exception ex) { Status = ex.Message; }
    }
}
