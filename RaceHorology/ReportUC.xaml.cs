using Microsoft.Web.WebView2.Core;
using RaceHorologyLib;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Drawing.Printing;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace RaceHorology
{
  internal class ReportItem
  {
    public string Text;
    public bool NeedsRaceRun = false;
    public Func<Race, RaceRun, IPDFReport> CreateReport;
    public Func<UserControl> UserControl;

    public override string ToString()
    {
      return Text;
    }
  }

  interface IReportSubUC
  {
    void HandleReportGenerator(IPDFReport reportGenerator);
    void Apply(IPDFReport reportGenerator);
  }


  /// <summary>
  /// Interaction logic for ReportUC.xaml
  /// </summary>
  public partial class ReportUC : UserControl
  {
    private Race _race;
    private FeeCheckDropdown _feeOptions;
    private CheckBox _feeConfirmation, _feePrefill, _feeAmounts, _feeExempt, _feeDeposit, _feeOverview, _feeControl, _feeSheets, _feeTeam, _feePaid;
    private bool _initializingFeeOptions;
    private bool _hadPaymentMarks;
    private string _paymentFingerprint;
    private string FeePreferencesKey => "EntryFeeReportOptions_" + _race.RaceType;
    public class FeePreferences
    {
      public string Report, PaymentFingerprint;
      public FeeGrouping Grouping;
      public bool Overview = true, Control = true, Sheets = true, Amounts = true, Team = true, Deposit = true,
        Exempt = true, Confirmation = true, Prefill, Paid, HadPaymentMarks;
    }
    private void saveFeePreferences()
    {
      if (_initializingFeeOptions || _race == null || _feeOptions == null || !(cmbReport.SelectedItem is ReportItem item)) return;
      var prefs = new FeePreferences {
        Report = item.Text, Grouping = cmbFeeGrouping.SelectedItem is CBItem group ? (FeeGrouping)group.Value : FeeGrouping.Club,
        Overview = _feeOverview.IsChecked == true, Control = _feeControl.IsChecked == true, Sheets = _feeSheets.IsChecked == true,
        Amounts = _feeAmounts.IsChecked == true, Team = _feeTeamPreference, Deposit = _feeDepositPreference,
        Exempt = _feeExempt.IsChecked == true, Confirmation = _feeConfirmation.IsChecked == true,
        Prefill = _feePrefill.IsChecked == true, Paid = _feePaid.IsChecked == true, HadPaymentMarks = _hadPaymentMarks, PaymentFingerprint = _paymentFingerprint
      };
      // UI preferences are not part of the fee/DSV transaction.
      try { _race.GetDataModel().GetDB().StoreKeyValue(FeePreferencesKey, Newtonsoft.Json.JsonConvert.SerializeObject(prefs)); }
      catch (Exception) { /* A report is still usable if preferences cannot be saved. */ }
    }
    private FeePreferences loadFeePreferences()
    {
      try
      {
        var raw = _race.GetDataModel().GetDB().GetKeyValue(FeePreferencesKey);
        return string.IsNullOrEmpty(raw) ? new FeePreferences() : Newtonsoft.Json.JsonConvert.DeserializeObject<FeePreferences>(raw) ?? new FeePreferences();
      }
      catch (Exception) { return new FeePreferences(); }
    }
    private bool _feeTeamPreference = true, _feeDepositPreference = true;
    private DelayedEventHandler _refreshDelay;
    IWarningLabelHandler _lblHandler;

    ReportItem _currentRI = null;
    RaceRun _currentRIRun = null;

    IPDFReport _currentReport;
    UserControl _currentSubUC;

    // Virtual URL that WebResourceRequested answers with the generated report
    const string PdfViewerBaseUrl = "https://report.racehorology.example/";
    Task<bool> _pdfViewerInit;
    byte[] _pdfData;
    int _pdfVersion;
    private int _previewRequest;
    private System.Windows.Threading.DispatcherTimer _feeRefreshTimer;
    private ulong? _feeNavigationId;
    private string _feeExpectedUrl;
    private bool FeeReportSelected => cmbReport?.SelectedItem is ReportItem item && item.Text == "Nenngeld/Kaution";

    private void invalidateFeePreview()
    {
      if (!FeeReportSelected) return;
      ++_previewRequest;
      _feeExpectedUrl = null;
      _feeNavigationId = null;
      btnPrint.IsEnabled = false;
    }

    private void entryFeesChanged(object sender, EventArgs args)
    {
      // The global save prompt may finish after the destination report tab
      // already became visible. Refresh again only after the transaction.
      invalidateFeePreview();
      if (FeeReportSelected) triggerRefresh();
    }


    public ReportUC()
    {
      InitializeComponent();

      _refreshDelay = new DelayedEventHandler(300, refreshTimout);
      _feeRefreshTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
      _feeRefreshTimer.Tick += (s,e) => {
        _feeRefreshTimer.Stop();
        if (IsVisible && FeeReportSelected) refreshPdf();
      };

      IsVisibleChanged += ReportUC_IsVisibleChanged;
    }

    private void ReportUC_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
      if (!(bool)e.OldValue && (bool)e.NewValue)
      {
        if (_race == null) return;
        invalidateFeePreview();
        UiUtilities.FillCmbRaceRun(cmbRaceRun, _race);
        cmbRaceRun.SelectCBItem(_race.GetDataModel().GetCurrentRaceRun());

        triggerRefresh();
      }
    }

    public void Init(Race race)
    {
      if (_race != null)
        WeakEventManager<AppDataModel, EventArgs>.RemoveHandler(_race.GetDataModel(), nameof(AppDataModel.EntryFeesChanged), entryFeesChanged);
      _race = race;
      WeakEventManager<AppDataModel, EventArgs>.AddHandler(_race.GetDataModel(), nameof(AppDataModel.EntryFeesChanged), entryFeesChanged);
      _initializingFeeOptions = true;
      var prefs = loadFeePreferences();
      _hadPaymentMarks = prefs.HadPaymentMarks;
      _paymentFingerprint = prefs.PaymentFingerprint;
      _feeTeamPreference = prefs.Team; _feeDepositPreference = prefs.Deposit;
      if (!prefs.Overview && !prefs.Control && !prefs.Sheets) prefs.Overview = true;
      _feeOptions = new FeeCheckDropdown("Ausgabeoptionen");
      _feeOverview = _feeOptions.AddOption("Mit Gesamtübersicht", prefs.Overview);
      _feeControl = _feeOptions.AddOption("Mit Kautions-/Startnummernliste", prefs.Control);
      _feeSheets = _feeOptions.AddOption("Mit Einzelblättern", prefs.Sheets);
      _feeOptions.AddSeparator();
      _feeAmounts = _feeOptions.AddOption("Mit Nenngeldern", prefs.Amounts);
      _feeTeam = _feeOptions.AddOption("Mit Mannschaftsnenngeldern", prefs.Team);
      _feeDeposit = _feeOptions.AddOption("Mit Kaution", prefs.Deposit);
      _feeExempt = _feeOptions.AddOption("Mit Nenngeldbefreiten", prefs.Exempt);
      _feeOptions.AddSeparator();
      _feeConfirmation = _feeOptions.AddOption("Mit Nenngeldbestätigung", prefs.Confirmation);
      _feePrefill = _feeOptions.AddOption("Bestätigung vorausgefüllt", prefs.Prefill);
      _feePrefill.Margin = new Thickness(18, 2, 2, 2);
      _feeOptions.AddSeparator();
      _feePaid = _feeOptions.AddOption("Mit Zahlvermerk", prefs.Paid);
      _feeOptions.Changed += (s, e) => {
        if (_initializingFeeOptions) return;
        updateFeeSectionOptions();
        if (_feeTeam.IsEnabled) _feeTeamPreference = _feeTeam.IsChecked == true;
        if (_feeDeposit.IsEnabled) _feeDepositPreference = _feeDeposit.IsChecked == true;
        saveFeePreferences();
        btnPrint.IsEnabled = false; triggerRefresh();
      };
      updateFeeSectionOptions();
      feeOptionsHost.Content = _feeOptions;
      cmbFeeGrouping.Items.Clear();
      cmbFeeGrouping.Items.Add(new CBItem { Text = "Verein", Value = FeeGrouping.Club });
      cmbFeeGrouping.Items.Add(new CBItem { Text = "Verband / Nation", Value = FeeGrouping.Nation });
      cmbFeeGrouping.Items.Add(new CBItem { Text = "Mannschaft", Value = FeeGrouping.Team });
      cmbFeeGrouping.SelectedIndex = Enum.IsDefined(typeof(FeeGrouping), prefs.Grouping) ? (int)prefs.Grouping : 0;

      List<ReportItem> items = new List<ReportItem>();
      items.Add(new ReportItem
      {
        Text = "Startliste",
        NeedsRaceRun = true,
        CreateReport = (r, rr) => { return (rr.Run == 1) ? (IPDFReport)new StartListReport(rr) : (IPDFReport)new StartListReport2ndRun(rr); },
        UserControl = () => new StdListPrintUC(false)
      });
      items.Add(new ReportItem
      {
        Text = "Vereinsmeldungen",
        NeedsRaceRun = false,
        CreateReport = (r, rr) => { return new ClubRegistrationReport(r); },
        UserControl = () => new StdListPrintUC(false)
      });
      items.Add(new ReportItem
      {
        Text = "Teilergebnisliste",
        NeedsRaceRun = true,
        CreateReport = (r, rr) => { return new RaceRunResultReport(rr); },
        UserControl = () => new StdListPrintUC(false)
      });
      items.Add(new ReportItem
      {
        Text = "Ergebnisliste",
        NeedsRaceRun = false,
        CreateReport = (r, rr) => { return (r.GetResultViewProvider() is DSVSchoolRaceResultViewProvider) ? new DSVSchoolRaceResultReport(r) : (r.GetResultViewProvider() is FISRaceResultViewProvider) ? new FISRaceResultReport(r) : new RaceResultReport(r); },
        UserControl = () => new StdListPrintUC(true)
      });
      items.Add(new ReportItem { Text = "Nenngeld/Kaution", CreateReport = (r, rr) => new EntryFeeReport(r, true) });
      items.Add(new ReportItem { Text = "Mannschaftsergebnisliste", NeedsRaceRun = false, CreateReport = (r, rr) => { return new TeamRaceResultReport(r); }, UserControl = () => new TeamResultsPrintUC() });
      items.Add(new ReportItem { Text = "Urkunden", NeedsRaceRun = false, CreateReport = (r, rr) => { return new Certificates(r, 10); }, UserControl = () => new CertificatesPrintUC() });
      items.Add(new ReportItem { Text = "Zeitnehmer Checkliste", NeedsRaceRun = true, CreateReport = (r, rr) => { return (rr.Run == 1) ? (IPDFReport)new TimerReport(rr) : (IPDFReport)new TimerReport(rr); } });
      items.Add(new ReportItem { Text = "Schiedsrichter Protokoll", NeedsRaceRun = true, CreateReport = (r, rr) => { return new RefereeProtocol(rr); } });
      items.Add(new ReportItem { Text = "Schiedsrichterbericht", NeedsRaceRun = false, CreateReport = (r, rr) => { return new RefereeReport(r); } });

      cmbReport.ItemsSource = items;
      cmbReport.SelectedIndex = Math.Max(0, items.FindIndex(i => i.Text == prefs.Report));
      _initializingFeeOptions = false;

      UiUtilities.FillCmbRaceRun(cmbRaceRun, _race);

      _lblHandler = new RaceCompletedWarningLabelHandler(_race, lblWarning);

    }

    private void btnSave_Click(object sender, RoutedEventArgs e)
    {
      GenerateReportPreview();
    }

    private async void btnPrint_Click(object sender, RoutedEventArgs e)
    {
      if (!await initPdfViewer())
        return;

      // The classic Windows print dialog is more compact than the one of WebView2; the preview is shown above anyway.
      // Only the WinForms dialog without UseEXDialog gets the classic one, Windows 11 replaces the newer API (used by WPF) with its modern dialog.
      var printer = new PrinterSettings { MinimumPage = 1, MaximumPage = 9999, FromPage = 1, ToPage = 1 };
      var dlg = new System.Windows.Forms.PrintDialog { PrinterSettings = printer, UseEXDialog = false, AllowSomePages = true };
      if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK)
        return;

      var page = printer.DefaultPageSettings;
      var settings = pdfViewer.CoreWebView2.Environment.CreatePrintSettings();
      settings.PrinterName = printer.PrinterName;
      settings.Copies = printer.Copies;
      settings.Collation = printer.Collate ? CoreWebView2PrintCollation.Collated : CoreWebView2PrintCollation.Uncollated;
      settings.Orientation = page.Landscape ? CoreWebView2PrintOrientation.Landscape : CoreWebView2PrintOrientation.Portrait;
      // WebView2 defaults to Letter with 1 cm margins; the report brings its own margins
      // PaperSize is in 1/100 inch, WebView2 expects inch
      settings.PageWidth = page.PaperSize.Width / 100.0;
      settings.PageHeight = page.PaperSize.Height / 100.0;
      settings.MarginTop = settings.MarginBottom = settings.MarginLeft = settings.MarginRight = 0;
      settings.ShouldPrintHeaderAndFooter = false;
      if (printer.Duplex == Duplex.Simplex)
        settings.Duplex = CoreWebView2PrintDuplex.OneSided;
      else if (printer.Duplex == Duplex.Vertical)
        settings.Duplex = CoreWebView2PrintDuplex.TwoSidedLongEdge;
      else if (printer.Duplex == Duplex.Horizontal)
        settings.Duplex = CoreWebView2PrintDuplex.TwoSidedShortEdge;
      if (printer.PrintRange == PrintRange.SomePages)
        settings.PageRanges = printer.FromPage + "-" + printer.ToPage;

      var status = await pdfViewer.CoreWebView2.PrintAsync(settings);
      if (status != CoreWebView2PrintStatus.Succeeded)
        MessageBox.Show(
          status == CoreWebView2PrintStatus.PrinterUnavailable ? "Der Drucker ist nicht verfügbar." : "Der Bericht konnte nicht gedruckt werden.",
          "Drucken", MessageBoxButton.OK, MessageBoxImage.Error);
    }

    private void btnRefresh_Click(object sender, RoutedEventArgs e)
    {
      refreshPdf();
    }

    private void cmbReport_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
      if (cmbReport.SelectedItem is ReportItem ri)
      {
        bool fee = ri.Text == "Nenngeld/Kaution";
        if (fee || _currentReport is EntryFeeReport) btnPrint.IsEnabled = false;
        cmbRaceRun.IsEnabled = ri.NeedsRaceRun;
        cmbRaceRun.Visibility = fee ? Visibility.Collapsed : Visibility.Visible;
        feeReportOptions.Visibility = fee ? Visibility.Visible : Visibility.Collapsed;
        lblWarning.Visibility = fee ? Visibility.Collapsed : Visibility.Visible;
        // Match the live-list combo boxes' inherited font size for this report.
        if (fee) cmbReport.ClearValue(Control.FontSizeProperty);
        else cmbReport.FontSize = 16;
        saveFeePreferences();
        triggerRefresh();
      }
    }

    private void cmbFeeGrouping_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
      if (!_initializingFeeOptions && _refreshDelay != null) { saveFeePreferences(); btnPrint.IsEnabled = false; triggerRefresh(); }
    }

    private void updateFeeSectionOptions()
    {
      var sections = new[] { _feeOverview, _feeControl, _feeSheets };
      int selected = sections.Count(c => c.IsChecked == true);
      // The sole remaining section cannot be unchecked; selecting another
      // automatically enables it again.
      foreach (var section in sections)
        section.IsEnabled = selected > 1 || section.IsChecked != true;
      _feeConfirmation.IsEnabled = _feeSheets.IsChecked == true;
      _feePrefill.IsEnabled = _feeConfirmation.IsEnabled && _feeConfirmation.IsChecked == true;
    }

    private void applyFeeOptions()
    {
      if (_currentReport is EntryFeeReport fee)
      {
        fee.Grouping = cmbFeeGrouping.SelectedItem is CBItem item ? (FeeGrouping)item.Value : FeeGrouping.Club;
        var settings = EntryFeeSettings.Load(_race.GetDataModel());
        var fees = settings.ForRace(_race.RaceType);
        bool teams = fees.HasTeamFees && EntryFeeCalculation.Registrations(_race).Count > 0;
        var selection = settings.PaymentForRace(_race.RaceType);
        var snapshot = settings.PaymentAmountsForRace(_race.RaceType);
        bool hasPayments = selection.HasMarks || (snapshot?.Amounts.Values.Any(v => v > 0m) == true);
        // Preserve the user's explicit preference for unchanged payments, but
        // turn the option on again when new payments have been recorded.
        string fingerprint = Newtonsoft.Json.JsonConvert.SerializeObject(new {
          selection, amounts = snapshot?.Amounts.OrderBy(p => p.Key, StringComparer.Ordinal).ToList()
        });
        // Avoid storing any participant identities in a separate UI preference.
        using (var sha = System.Security.Cryptography.SHA256.Create())
          fingerprint = Convert.ToBase64String(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(fingerprint)));
        bool autoPaymentChanged = hasPayments != _hadPaymentMarks || fingerprint != _paymentFingerprint;
        _initializingFeeOptions = true;
        try
        {
          _feeDeposit.IsEnabled = fees.HasDeposit;
          _feeDeposit.IsChecked = fees.HasDeposit && _feeDepositPreference;
          _feeTeam.IsEnabled = teams && fee.Grouping != FeeGrouping.Team;
          _feeTeam.IsChecked = teams && (fee.Grouping == FeeGrouping.Team || _feeTeamPreference);
          if (hasPayments && autoPaymentChanged) _feePaid.IsChecked = true;
          _hadPaymentMarks = hasPayments; _paymentFingerprint = fingerprint;
        }
        finally { _initializingFeeOptions = false; }
        if (autoPaymentChanged) saveFeePreferences();
        updateFeeSectionOptions();
        fee.ShowOverview = _feeOverview.IsChecked == true;
        fee.ShowControlList = _feeControl.IsChecked == true;
        fee.ShowIndividualSheets = _feeSheets.IsChecked == true;
        fee.ShowTeamFees = teams && (fee.Grouping == FeeGrouping.Team || _feeTeam.IsChecked == true);
        fee.PrefillConfirmation = _feePrefill.IsEnabled && _feePrefill.IsChecked == true;
        fee.Confirmation = _feeConfirmation.IsEnabled && _feeConfirmation.IsChecked == true;
        fee.ShowFees = _feeAmounts.IsChecked == true;
        fee.ShowExempt = _feeExempt.IsChecked == true;
        fee.ShowDeposit = _feeDeposit.IsEnabled && _feeDeposit.IsChecked == true;
        fee.ShowPaymentStatus = _feePaid.IsChecked == true;
      }
    }

    private void cmbRaceRun_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
      CBItem selected = (sender as ComboBox).SelectedValue as CBItem;
      RaceRun selectedRaceRun = selected?.Value as RaceRun;

      triggerRefresh();
    }


    private void GenerateReportPreview()
    {
      getSelectedReport();
      try
      {
        applyFeeOptions();
        if (_currentReport != null)
          RaceListsUC.CreateAndOpenReport(_currentReport);
      }
      catch (Exception ex) when (_currentReport is EntryFeeReport)
      {
        MessageBox.Show(ex.Message, "Nenngeldbericht", MessageBoxButton.OK, MessageBoxImage.Error);
      }
    }


    private void triggerRefresh()
    {
      if (!IsVisible || _refreshDelay == null) return;
      if (FeeReportSelected)
      {
        invalidateFeePreview();
        _feeRefreshTimer.Stop();
        _feeRefreshTimer.Start();
      }
      else
      {
        _feeRefreshTimer.Stop();
        _refreshDelay.Delayed(null, null);
      }
    }

    private async void refreshPdf()
    {
      bool feePreview = FeeReportSelected;
      _feeRefreshTimer?.Stop();
      invalidateFeePreview();
      int request = ++_previewRequest;
      var reportGenerator = getSelectedReport();
      if (reportGenerator != null)
      {
        try
        {
          applyFeeOptions();
          var reportSubUC = _currentSubUC as IReportSubUC;
          if (reportSubUC != null) reportSubUC.Apply(_currentReport);
          using (var ms = new MemoryStream())
          {
            _currentReport.Generate(ms);
            _pdfData = ms.ToArray();
          }
        }
        catch (Exception ex) when (_currentReport is EntryFeeReport)
        {
          _pdfData = null;
          btnPrint.IsEnabled = false;
          if (pdfViewer.CoreWebView2 != null)
            pdfViewer.CoreWebView2.Navigate("about:blank");
          MessageBox.Show(ex.Message, "Nenngeldbericht", MessageBoxButton.OK, MessageBoxImage.Error);
          return;
        }

        if (await initPdfViewer())
        {
          if (request != _previewRequest && (feePreview || FeeReportSelected)) return;
          btnPrint.IsEnabled = false;
          // A new URL per refresh, otherwise the viewer may show a cached version.
          string url = PdfViewerBaseUrl + "report" + (++_pdfVersion) + ".pdf";
          if (feePreview) _feeExpectedUrl = url;
          pdfViewer.CoreWebView2.Navigate(url);
        }
      }
    }

    private Task<bool> initPdfViewer()
    {
      if (_pdfViewerInit == null)
        _pdfViewerInit = doInitPdfViewer();
      return _pdfViewerInit;
    }

    private async Task<bool> doInitPdfViewer()
    {
      try
      {
        // WebView2 would store its data next to the exe by default, which is not writable below Program Files
        string userDataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RaceHorology", "WebView2");
        var environment = await CoreWebView2Environment.CreateAsync(null, userDataFolder);
        await pdfViewer.EnsureCoreWebView2Async(environment);
      }
      catch (WebView2RuntimeNotFoundException)
      {
        pdfViewer.Visibility = Visibility.Collapsed;
        txtNoPdfViewer.Visibility = Visibility.Visible;
        btnPrint.IsEnabled = false;
        return false;
      }

      var settings = pdfViewer.CoreWebView2.Settings;
      settings.AreDevToolsEnabled = false;
      settings.IsStatusBarEnabled = false;
      // Printing and saving are done with the buttons below the preview
      settings.HiddenPdfToolbarItems =
        CoreWebView2PdfToolbarItems.Print | CoreWebView2PdfToolbarItems.Save | CoreWebView2PdfToolbarItems.SaveAs |
        CoreWebView2PdfToolbarItems.FullScreen | CoreWebView2PdfToolbarItems.Rotate | CoreWebView2PdfToolbarItems.PageLayout |
        CoreWebView2PdfToolbarItems.MoreSettings;

      pdfViewer.CoreWebView2.AddWebResourceRequestedFilter(PdfViewerBaseUrl + "*", CoreWebView2WebResourceContext.All);
      pdfViewer.CoreWebView2.WebResourceRequested += pdfViewer_WebResourceRequested;
      pdfViewer.CoreWebView2.NavigationStarting += (s, e) => {
        if (FeeReportSelected && e.Uri == _feeExpectedUrl) _feeNavigationId = e.NavigationId;
      };
      pdfViewer.CoreWebView2.NavigationCompleted += (s, e) => {
        if (FeeReportSelected && (!_feeNavigationId.HasValue || _feeNavigationId.Value != e.NavigationId)) return;
        if (_pdfData != null) btnPrint.IsEnabled = e.IsSuccess;
      };
      pdfViewer.PreviewKeyDown += pdfViewer_PreviewKeyDown;
      return true;
    }

    private void pdfViewer_PreviewKeyDown(object sender, KeyEventArgs e)
    {
      // Same as the hidden toolbar items: printing and saving are done with the buttons below the preview
      if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && (e.Key == Key.P || e.Key == Key.S))
        e.Handled = true;
    }

    private void pdfViewer_WebResourceRequested(object sender, CoreWebView2WebResourceRequestedEventArgs e)
    {
      var stream = new MemoryStream(_pdfData ?? new byte[0], false);
      e.Response = pdfViewer.CoreWebView2.Environment.CreateWebResourceResponse(stream, 200, "OK", "Content-Type: application/pdf");
    }

    private void refreshTimout(object sender, TextChangedEventArgs e)
    {
      if (!FeeReportSelected) refreshPdf();
    }

    private IPDFReport getSelectedReport()
    {
      if (cmbReport.SelectedItem is ReportItem ri)
      {
        RaceRun selectedRaceRun = null;
        if (ri.NeedsRaceRun)
        {
          CBItem selected = cmbRaceRun.SelectedValue as CBItem;
          selectedRaceRun = selected?.Value as RaceRun;
        }
        // Each fee preview/export uses a fresh report instance and options.
        if (ri.Text != "Nenngeld/Kaution" && _currentRI == ri && (!ri.NeedsRaceRun || (ri.NeedsRaceRun && _currentRIRun == selectedRaceRun)))
          return _currentReport;

        if (_currentSubUC != null)
        {
          _currentSubUC = null;
          addOptions.Content = null;
        }

        _currentRI = ri;
        _currentRIRun = selectedRaceRun;
        _currentReport = ri.CreateReport(_race, selectedRaceRun);

        if (ri.UserControl != null)
        {
          var uc = ri.UserControl();

          addOptions.Content = uc;
          _currentSubUC = uc;

          var reportSubUC = _currentSubUC as IReportSubUC;
          reportSubUC.HandleReportGenerator(_currentReport);
        }

        return _currentReport;
      }
      return null;
    }
  }
}
