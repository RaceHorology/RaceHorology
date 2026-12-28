using Microsoft.Web.WebView2.Core;
using RaceHorologyLib;
using System;
using System.Collections.Generic;
using System.IO;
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
    public bool IsTeam = false;
    public bool IsCertificate = false;
    public bool SupportsGrouping = false;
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
    private DelayedEventHandler _refreshDelay;
    IWarningLabelHandler _lblHandler;

    ReportItem _currentRI = null;
    RaceRun _currentRIRun = null;

    IPDFReport _currentReport;
    UserControl _currentSubUC;
    readonly Dictionary<string, string> _printGroupings = new Dictionary<string, string>();
    bool _fillingGrouping;
    bool _fillingCertificateControls;
    bool _certificatePerMember;
    bool _printing;
    ReportItem _runSelectionItem;

    // Virtual URL that WebResourceRequested answers with the generated report
    const string PdfViewerBaseUrl = "https://report.racehorology.example/";
    Task<bool> _pdfViewerInit;
    byte[] _pdfData;
    int _pdfVersion;


    public ReportUC()
    {
      InitializeComponent();

      _refreshDelay = new DelayedEventHandler(300, refreshTimout);

      IsVisibleChanged += ReportUC_IsVisibleChanged;
    }

    private void ReportUC_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
      if (!(bool)e.OldValue && (bool)e.NewValue)
      {
        if (_race == null) return;
        fillRunSelection(cmbReport.SelectedItem as ReportItem);
        if (cmbReport.SelectedItem is ReportItem item && item.NeedsRaceRun && !item.IsTeam)
          cmbRaceRun.SelectCBItem(_race.GetDataModel().GetCurrentRaceRun());

        triggerRefresh();
      }
    }

    public void Init(Race race)
    {
      _lblHandler?.Dispose();
      _race = race;
      _printGroupings.Clear();
      _currentRI = null;
      _runSelectionItem = null;
      _certificatePerMember = false;
      fillCertificateStandings();

      List<ReportItem> items = new List<ReportItem>();
      items.Add(new ReportItem
      {
        Text = "Startliste",
        SupportsGrouping = true,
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
        SupportsGrouping = true,
        NeedsRaceRun = true,
        CreateReport = (r, rr) => { return new RaceRunResultReport(rr); },
        UserControl = () => new StdListPrintUC(false)
      });
      items.Add(new ReportItem
      {
        Text = "Ergebnisliste",
        SupportsGrouping = true,
        NeedsRaceRun = false,
        CreateReport = (r, rr) => { return (r.GetResultViewProvider() is DSVSchoolRaceResultViewProvider) ? new DSVSchoolRaceResultReport(r) : (r.GetResultViewProvider() is FISRaceResultViewProvider) ? new FISRaceResultReport(r) : new RaceResultReport(r); },
        UserControl = () => new StdListPrintUC(true)
      });
      cmbTeamStanding.Items.Clear();
      for (int slot = 1; slot <= 3; slot++)
        if (race.RaceConfiguration.GetTeamRaceResultConfig(slot) != null)
          cmbTeamStanding.Items.Add(new CBItem { Text = race.RaceConfiguration.GetTeamStandingLabel(slot), Value = slot });
      if (cmbTeamStanding.Items.Count > 0)
      {
        cmbTeamStanding.SelectedIndex = 0;
        items.Add(new ReportItem { Text = "Mannschaftswertungen", IsTeam = true, SupportsGrouping = true,
          CreateReport = (r, rr) => new TeamRaceResultReport(r, (int)((CBItem)cmbTeamStanding.SelectedValue).Value) { SelectedRun = rr, Grouping = "" },
          UserControl = () => new TeamResultsPrintUC() });
      }
      items.Add(new ReportItem { Text = "Urkunden", IsCertificate = true, SupportsGrouping = true, NeedsRaceRun = false, CreateReport = (r, rr) => { return new Certificates(r, 10); }, UserControl = () => new CertificatesPrintUC() });
      items.Add(new ReportItem { Text = "Zeitnehmer Checkliste", NeedsRaceRun = true, CreateReport = (r, rr) => { return (rr.Run == 1) ? (IPDFReport)new TimerReport(rr) : (IPDFReport)new TimerReport(rr); } });
      items.Add(new ReportItem { Text = "Schiedsrichter Protokoll", NeedsRaceRun = true, CreateReport = (r, rr) => { return new RefereeProtocol(rr); } });
      items.Add(new ReportItem { Text = "Schiedsrichterbericht", NeedsRaceRun = false, CreateReport = (r, rr) => { return new RefereeReport(r); } });

      cmbReport.ItemsSource = items;
      cmbReport.SelectedIndex = 0;

      fillRunSelection(cmbReport.SelectedItem as ReportItem);
      fillCertificateSelection();
      fillGroupingSelection();

      _lblHandler = new RaceCompletedWarningLabelHandler(_race, lblWarning);

    }

    private void btnSave_Click(object sender, RoutedEventArgs e)
    {
      GenerateReportPreview();
    }

    private async void btnPrint_Click(object sender, RoutedEventArgs e)
    {
      if (_printing) return;
      _printing = true;
      btnPrint.IsEnabled = false;
      try { await printSelectedReport(); }
      finally { _printing = false; btnPrint.IsEnabled = pdfViewer.Visibility == Visibility.Visible; triggerRefresh(); }
    }

    private async Task printSelectedReport()
    {
      if (!await initPdfViewer())
        return;
      var report = prepareSelectedReport();
      if (report == null) return;
      using (var stream = new MemoryStream())
      {
        report.Generate(stream);
        _pdfData = stream.ToArray();
      }
      var loaded = new TaskCompletionSource<bool>();
      var url = PdfViewerBaseUrl + "report" + (++_pdfVersion) + ".pdf";
      ulong? navigationId = null;
      EventHandler<CoreWebView2NavigationStartingEventArgs> starting = (s, args) =>
      { if (args.Uri == url) navigationId = args.NavigationId; };
      EventHandler<CoreWebView2NavigationCompletedEventArgs> completed = (s, args) =>
      { if (navigationId == args.NavigationId) loaded.TrySetResult(args.IsSuccess); };
      pdfViewer.CoreWebView2.NavigationStarting += starting;
      pdfViewer.CoreWebView2.NavigationCompleted += completed;
      try
      {
        pdfViewer.CoreWebView2.Navigate(url);
        if (await Task.WhenAny(loaded.Task, Task.Delay(15000)) != loaded.Task || !await loaded.Task)
        {
          MessageBox.Show("Die aktuelle PDF-Vorschau konnte nicht geladen werden. Bitte erneut versuchen.", "Drucken");
          return;
        }
      }
      finally
      {
        pdfViewer.CoreWebView2.NavigationStarting -= starting;
        pdfViewer.CoreWebView2.NavigationCompleted -= completed;
      }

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
        cmbTeamStanding.Visibility = ri.IsTeam ? Visibility.Visible : Visibility.Collapsed;
        fillRunSelection(ri);
        fillCertificateSelection();
        fillGroupingSelection();
        triggerRefresh();
      }
    }

    private void fillRunSelection(ReportItem ri)
    {
      if (_race == null || ri == null) return;
      cmbRaceRun.Visibility = ri.IsCertificate ? Visibility.Collapsed : Visibility.Visible;
      if (ri.IsCertificate) return;
      bool sameReport = _runSelectionItem == ri;
      _runSelectionItem = ri;
      var previousRun = (cmbRaceRun.SelectedValue as CBItem)?.Value as RaceRun;
      UiUtilities.FillCmbRaceRun(cmbRaceRun, _race);
      if (ri.IsTeam)
      {
        cmbRaceRun.Items.Insert(0, new CBItem { Text = "Gesamt", Value = null });
        if (!sameReport || previousRun == null || !cmbRaceRun.SelectCBItem(previousRun)) cmbRaceRun.SelectedIndex = 0;
      }
      else if (previousRun != null) cmbRaceRun.SelectCBItem(previousRun);
      cmbRaceRun.IsEnabled = ri.NeedsRaceRun || ri.IsTeam;
    }

    private void cmbTeamStanding_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
      if (cmbReport.SelectedItem is ReportItem ri && ri.IsTeam)
      { _currentRI = null; fillGroupingSelection(); triggerRefresh(); }
    }

    private int certificateStandingSlot => (cmbCertificateStanding.SelectedItem as CBItem)?.Value is int slot ? slot : 0;

    private void fillCertificateStandings()
    {
      _fillingCertificateControls = true;
      try
      {
        cmbCertificateStanding.Items.Clear();
        cmbCertificateStanding.Items.Add(new CBItem { Text = "Einzelwertung", Value = 0 });
        for (int slot = 1; slot <= 3; slot++)
          if (_race.RaceConfiguration.GetTeamRaceResultConfig(slot) != null)
            cmbCertificateStanding.Items.Add(new CBItem { Text = _race.RaceConfiguration.GetTeamStandingLabel(slot), Value = slot });
        cmbCertificateStanding.SelectedIndex = 0;
        cmbCertificateMode.Items.Clear();
        cmbCertificateMode.Items.Add(new CBItem { Text = "Je Mannschaft", Value = false });
        cmbCertificateMode.Items.Add(new CBItem { Text = "Je Läufer", Value = true });
        cmbCertificateMode.SelectCBItem(true);
      }
      finally { _fillingCertificateControls = false; }
    }

    private void fillCertificateSelection()
    {
      if (cmbCertificateStanding == null || cmbCertificateMode == null) return;
      bool certificate = cmbReport.SelectedItem is ReportItem item && item.IsCertificate;
      bool team = certificateStandingSlot > 0;
      _fillingCertificateControls = true;
      try
      {
        cmbCertificateStanding.Visibility = cmbCertificateMode.Visibility = certificate ? Visibility.Visible : Visibility.Collapsed;
        cmbCertificateMode.IsEnabled = team;
        cmbCertificateMode.SelectCBItem(team ? _certificatePerMember : true);
        if (certificate && _currentSubUC is CertificatesPrintUC options)
          options.SetTeamMode(team);
      }
      finally { _fillingCertificateControls = false; }
    }

    private void cmbCertificateStanding_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
      if (_fillingCertificateControls || !(cmbReport.SelectedItem is ReportItem item) || !item.IsCertificate) return;
      fillCertificateSelection();
      fillGroupingSelection();
      triggerRefresh();
    }

    private void cmbCertificateMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
      if (_fillingCertificateControls || !(cmbReport.SelectedItem is ReportItem item) || !item.IsCertificate || certificateStandingSlot == 0) return;
      _certificatePerMember = (cmbCertificateMode.SelectedItem as CBItem)?.Value is bool perMember && perMember;
      triggerRefresh();
    }

    private string groupingKey(ReportItem item)
    {
      if (item.IsCertificate) return item.Text + ":" + certificateStandingSlot;
      return item.Text + (item.IsTeam ? ":" + ((cmbTeamStanding.SelectedItem as CBItem)?.Value ?? 0) : "");
    }

    private void fillGroupingSelection()
    {
      if (cmbGrouping == null || _race == null) return;
      var item = cmbReport.SelectedItem as ReportItem;
      cmbGrouping.Visibility = item?.SupportsGrouping == true ? Visibility.Visible : Visibility.Collapsed;
      if (item?.SupportsGrouping != true) return;
      bool teamGrouping = item.IsTeam || (item.IsCertificate && certificateStandingSlot > 0);
      _fillingGrouping = true;
      try
      {
        string key = groupingKey(item);
        if (!_printGroupings.TryGetValue(key, out string grouping))
        {
          // Initial suggestion only; afterwards the print grouping is independent.
          var run = (cmbRaceRun.SelectedItem as CBItem)?.Value as RaceRun ?? _race.GetRun(0);
          grouping = teamGrouping ? "" : item.Text == "Startliste" ? run?.GetStartListProvider()?.ActiveGrouping
            : item.Text == "Teilergebnisliste" ? run?.GetResultViewProvider()?.ActiveGrouping
            : _race.GetResultViewProvider()?.ActiveGrouping;
          grouping = grouping ?? "";
        }
        cmbGrouping.Items.Clear();
        cmbGrouping.Items.Add(new CBItem { Text = "Ohne Unterteilung", Value = "" });
        cmbGrouping.Items.Add(new CBItem { Text = "Kategorie", Value = "Participant.Sex" });
        cmbGrouping.Items.Add(new CBItem { Text = "Klasse", Value = "Participant.Class" });
        cmbGrouping.Items.Add(new CBItem { Text = "Gruppe", Value = "Participant.Group" });
        if (!teamGrouping) cmbGrouping.Items.Add(new CBItem { Text = "Verein", Value = "Participant.Club" });
        cmbGrouping.Items.Add(new CBItem { Text = "Verband/Nation", Value = "Participant.Nation" });
        int slot = item.IsTeam ? (int)((cmbTeamStanding.SelectedItem as CBItem)?.Value ?? 1) : item.IsCertificate && teamGrouping ? certificateStandingSlot : 1;
        if (teamGrouping || _race.GetDataModel().GetTeamGroups(slot).Count > 0)
          cmbGrouping.Items.Add(new CBItem { Text = "Mannschaftsgruppe", Value = teamGrouping ? "Team.Group" : "Participant.TeamGroup" });
        if (!cmbGrouping.SelectCBItem(grouping)) cmbGrouping.SelectedIndex = 0;
        _printGroupings[key] = (cmbGrouping.SelectedItem as CBItem)?.Value as string ?? "";
      }
      finally { _fillingGrouping = false; }
    }

    private void cmbGrouping_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
      if (_fillingGrouping || !(cmbReport.SelectedItem is ReportItem item) || !item.SupportsGrouping) return;
      _printGroupings[groupingKey(item)] = (cmbGrouping.SelectedItem as CBItem)?.Value as string ?? "";
      triggerRefresh();
    }

    private void cmbRaceRun_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
      CBItem selected = (sender as ComboBox).SelectedValue as CBItem;
      RaceRun selectedRaceRun = selected?.Value as RaceRun;

      triggerRefresh();
    }


    private void GenerateReportPreview()
    {
      var report = prepareSelectedReport();
      if (report != null)
        RaceListsUC.CreateAndOpenReport(report);
    }


    private void triggerRefresh()
    {
      if (IsVisible)
        _refreshDelay.Delayed(null, null);
    }

    private async void refreshPdf()
    {
      if (_printing) return;
      var reportGenerator = prepareSelectedReport();
      if (reportGenerator != null)
      {

        MemoryStream ms = new MemoryStream();
        _currentReport.Generate(ms);
        _pdfData = ms.ToArray();

        if (await initPdfViewer() && !_printing)
          // A new URL per refresh, otherwise the viewer may show a cached version
          pdfViewer.CoreWebView2.Navigate(PdfViewerBaseUrl + "report" + (++_pdfVersion) + ".pdf");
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
      refreshPdf();
    }

    private IPDFReport prepareSelectedReport()
    {
      var report = getSelectedReport();
      if (report == null) return null;
      (_currentSubUC as IReportSubUC)?.Apply(report);
      string grouping = (cmbGrouping.SelectedItem as CBItem)?.Value as string ?? "";
      if (report is PDFReport list && cmbReport.SelectedItem is ReportItem item && item.SupportsGrouping)
        list.Grouping = grouping;
      if (report is Certificates certificates)
      {
        certificates.TeamStandingSlot = certificateStandingSlot;
        certificates.CertificatePerScoringMember = certificateStandingSlot > 0 && _certificatePerMember;
        if (certificateStandingSlot > 0) certificates.TeamGrouping = grouping;
        else certificates.IndividualGrouping = grouping;
        (_currentSubUC as CertificatesPrintUC)?.SetTeamMode(certificateStandingSlot > 0);
      }
      return report;
    }

    private IPDFReport getSelectedReport()
    {
      if (cmbReport.SelectedItem is ReportItem ri)
      {
        RaceRun selectedRaceRun = null;
        if (ri.NeedsRaceRun || ri.IsTeam)
        {
          CBItem selected = cmbRaceRun.SelectedValue as CBItem;
          selectedRaceRun = selected?.Value as RaceRun;
        }
        if (ri.NeedsRaceRun && selectedRaceRun == null) return null;
        if (ri.IsTeam && !(cmbTeamStanding.SelectedItem is CBItem)) return null;
        if (_currentRI == ri && ri.IsTeam && _currentReport is TeamRaceResultReport teamReport)
        {
          teamReport.SelectedRun = selectedRaceRun;
          _currentRIRun = selectedRaceRun;
          return teamReport;
        }
        if (_currentRI == ri && (!(ri.NeedsRaceRun || ri.IsTeam) || _currentRIRun == selectedRaceRun))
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
          uc.AddHandler(ComboBox.SelectionChangedEvent, new SelectionChangedEventHandler((s, e) => triggerRefresh()));
          uc.AddHandler(CheckBox.CheckedEvent, new RoutedEventHandler((s, e) => triggerRefresh()));
          uc.AddHandler(CheckBox.UncheckedEvent, new RoutedEventHandler((s, e) => triggerRefresh()));
          uc.AddHandler(TextBox.TextChangedEvent, new TextChangedEventHandler((s, e) => triggerRefresh()));
        }

        return _currentReport;
      }
      return null;
    }
  }
}
