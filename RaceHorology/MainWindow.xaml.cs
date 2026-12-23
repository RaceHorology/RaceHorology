/*
 *  Copyright (C) 2019 - 2026 by Sven Flossmann & Co-Authors (CREDITS.TXT)
 *
 *  This file is part of Race Horology.
 *
 *  Race Horology is free software: you can redistribute it and/or modify
 *  it under the terms of the GNU Affero General Public License as published by
 *  the Free Software Foundation, either version 3 of the License, or
 *  any later version.
 *
 *  Race Horology is distributed in the hope that it will be useful,
 *  but WITHOUT ANY WARRANTY; without even the implied warranty of
 *  MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 *  GNU Affero General Public License for more details.
 *
 *  You should have received a copy of the GNU Affero General Public License
 *  along with Race Horology.  If not, see <http://www.gnu.org/licenses/>.
 *
 *  Diese Datei ist Teil von Race Horology.
 *
 *  Race Horology ist Freie Software: Sie können es unter den Bedingungen
 *  der GNU Affero General Public License, wie von der Free Software Foundation,
 *  Version 3 der Lizenz oder (nach Ihrer Wahl) jeder neueren
 *  veröffentlichten Version, weiter verteilen und/oder modifizieren.
 *
 *  Race Horology wird in der Hoffnung, dass es nützlich sein wird, aber
 *  OHNE JEDE GEWÄHRLEISTUNG, bereitgestellt; sogar ohne die implizite
 *  Gewährleistung der MARKTFÄHIGKEIT oder EIGNUNG FÜR EINEN BESTIMMTEN ZWECK.
 *  Siehe die GNU Affero General Public License für weitere Details.
 *
 *  Sie sollten eine Kopie der GNU Affero General Public License zusammen mit diesem
 *  Programm erhalten haben. Wenn nicht, siehe <https://www.gnu.org/licenses/>.
 *
 */

using AutoUpdaterDotNET;
using Microsoft.Win32;
using RaceHorologyLib;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Media;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace RaceHorology
{

  // Shortcut Singleton
  public sealed class ShortcutSingleton
  {
    private ShortcutSingleton() { }
    private static ShortcutSingleton instance = null;
    public static ShortcutSingleton Instance
    {
      get
      {
        if (instance == null)
        {
          instance = new ShortcutSingleton();
        }
        return instance;
      }
    }

    public void EmitSave()
    {
      var handler = Save;
      if (handler != null) Save.Invoke();
    }

    public delegate void SaveHandler();
    public event SaveHandler Save;
  }


  /// <summary>
  /// Interaction logic for MainWindow.xaml
  /// Main entry point of the application
  /// </summary>
  public partial class MainWindow : Window
  {
    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

    // Private data structures
    AppDataModel _dataModel;
    MainWindowMenuVM _menuVM;

    MruList _mruList;
    DSVAlpin2HTTPServer _alpinServer;
    LiveRelayManager _liveRelays;
    string _appTitle;

    RHAlgeTimyUSB.AlgeTimyUSB _timyUSB;

    /// <summary>
    /// Constructor of MainWindow
    /// </summary>
    public MainWindow()
    {
      string version;
      Logger.Info("Application started");

      InitializeComponent();

      //autoUpdater
      Assembly assembly = Assembly.GetEntryAssembly();
      if (assembly == null)
        assembly = Assembly.GetExecutingAssembly();

      if (assembly != null)
      {
        FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(assembly.Location);
        version = fvi.ProductVersion;
      }
      else
        version = "0.0.0.0"; // for Local Debug use

      AutoUpdater.ReportErrors = true;
      AutoUpdater.InstalledVersion = new Version(version);
      AutoUpdater.UpdateFormSize = new System.Drawing.Size(800, 600);
      AutoUpdater.ShowRemindLaterButton = false;
      AutoUpdater.PersistenceProvider = new JsonFilePersistenceProvider(Path.Combine(Environment.CurrentDirectory, "autoUpdateSettings.json"));
      AutoUpdater.Synchronous = true;
      AutoUpdater.Mandatory = true;

      // Remember the Application Name
      _appTitle = this.Title;
      updateAppTitle();

      // Last recently used files in menu
      _mruList = new MruList("RaceHorology", mnuRecentFiles, 10);
      _mruList.FileSelected += OpenDatabase;

      _menuVM = new MainWindowMenuVM();
      mnuMain.DataContext = _menuVM;

      configureEpxortMenu(mnuExport);

      StartDSVAlpinServer();

      UpdateLiveTimingDeviceStatus(null, null);

      _timyUSB = new RHAlgeTimyUSB.AlgeTimyUSB();

      //Watching Network IP changes - this allows automatic restart of web server
      NetworkChange.NetworkAddressChanged += AddressChangedCallback;
    }

    private void AddressChangedCallback(object sender, EventArgs e)
    {
      NetworkInterface[] adapters = NetworkInterface.GetAllNetworkInterfaces();
      foreach (NetworkInterface n in adapters)
      {
        Console.WriteLine("   {0} is {1}", n.Name, n.OperationalStatus);

        Dispatcher.Invoke(StartDSVAlpinServer);
        break;
      }
    }

    protected override void OnClosed(EventArgs e)
    {
      CloseDatabase();
      StopDSVAlpinServer();
      RaceHorology.Properties.Settings.Default.Save(); // TODO: Need to add later on to ExitApplication function when it was merged.
    }

    /// <summary>
    /// "File Create" callback - opens a data base
    /// </summary>
    private void NewCommandBinding_Executed(object sender, ExecutedRoutedEventArgs e)
    {
      SaveFileDialog openFileDialog = new SaveFileDialog();
      openFileDialog.DefaultExt = ".mdb";
      openFileDialog.Filter = "Race Horology Daten|*.mdb";
      openFileDialog.OverwritePrompt = true;
      if (openFileDialog.ShowDialog() == true)
      {
        string dbPath = openFileDialog.FileName;
        OpenDatabase(new Database().CreateDatabase(dbPath));
      }
    }

    /// <summary>
    /// "File Open" callback - opens a data base
    /// </summary>
    private void OpenCommandBinding_Executed(object sender, ExecutedRoutedEventArgs e)
    {
      OpenFileDialog openFileDialog = new OpenFileDialog();
      openFileDialog.DefaultExt = ".mdb";
      openFileDialog.Filter = "Race Horology Dateien|*.mdb";
      if (openFileDialog.ShowDialog() == true)
      {
        string dbPath = openFileDialog.FileName;
        OpenDatabase(dbPath);
      }
    }


    private void SaveCommandBinding_Executed(object sender, ExecutedRoutedEventArgs e)
    {
      ShortcutSingleton.Instance.EmitSave();
    }


    /// <summary>
    /// File Close - closes the data base
    /// </summary>
    private void CloseCommandBinding_Executed(object sender, ExecutedRoutedEventArgs e)
    {
      CloseDatabase();
    }

    /// <summary>
    /// Applicaton Exit
    /// </summary>
    private void ApplicationClose(object sender, RoutedEventArgs e)
    {
      CloseDatabase();
      StopDSVAlpinServer();
      Environment.Exit(0);
    }

    private void OptionsCommandBinding_Executed(object sender, ExecutedRoutedEventArgs e)
    {
      SettingsDlg dlg = new SettingsDlg();
      dlg.Owner = this;
      dlg.ShowDialog();
    }


    private void HandTimeCommandBinding_Executed(object sender, ExecutedRoutedEventArgs e)
    {
      var race = _dataModel.GetCurrentRace();

      if (race == null)
        return;

      HandTimingDlg dlg = new HandTimingDlg();
      dlg.Init(_dataModel, race);
      dlg.Owner = this;
      dlg.Show();
    }

    private void CertificateDesignerCommandBinding_Executed(object sender, ExecutedRoutedEventArgs e)
    {
      var race = _dataModel.GetCurrentRace();

      if (race == null)
        return;

      CertificateDesignerDlg dlg = new CertificateDesignerDlg();
      dlg.Init(_dataModel, race);
      dlg.Owner = this;
      dlg.Show();
    }

    private void ImportTimeCommandBinding_Executed(object sender, ExecutedRoutedEventArgs e)
    {
      var race = _dataModel.GetCurrentRace();

      if (race == null)
        return;

      if (_timingDevice is IImportTime importDevice)
      {
        ImportTimeDlg dlg = new ImportTimeDlg();
        dlg.Init(_dataModel, race, importDevice);
        dlg.Owner = this;
        dlg.Show();
      }
      else
        MessageBox.Show("Das aktuelle Zeitmessgeräte erlaubt kein Importieren von Zeiten.");
    }


    private void DeleteRunResultsCommandBinding_Executed(object sender, ExecutedRoutedEventArgs e)
    {
      var race = _dataModel.GetCurrentRace();

      if (race == null)
        return;

      var res = MessageBox.Show(
        string.Format("Sollen wirklich alle Zeiten des Rennens {0} gelöscht werden?", race.ToString()),
        "Zeiten löschen?",
        MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);

      if (res == MessageBoxResult.No)
        return;

      foreach (var rr in race.GetRuns())
      {
        rr.DeleteRunResults();
      }
    }


    private void HelpCommandBinding_Executed(object sender, ExecutedRoutedEventArgs e)
    {
      AboutDlg dlg = new AboutDlg();
      dlg.Owner = this;
      dlg.ShowDialog();
    }

    private void WhatsAppInfoChannelCommandBinding_Executed(object sender, ExecutedRoutedEventArgs e)
    {
      System.Diagnostics.Process.Start("https://chat.whatsapp.com/JwqeP0mha1m5RtEGx11vLv");
    }

    private void OnlineDocumentationCommandBinding_Executed(object sender, ExecutedRoutedEventArgs e)
    {
      System.Diagnostics.Process.Start("https://docs.race-horology.com");
    }

    private void AutoUpdaterCommandBinding_Executed(object sender, ExecutedRoutedEventArgs e)
    {
      string channel;
      if (Properties.Settings.Default.UpdateChannel == "Test")
        channel = "beta";
      else
        channel = "stable";

      string updateURL = "https://update.race-horology.com/channels/" + channel + "-channel.xml";
      AutoUpdater.Start(updateURL);
    }

    /// <summary>
    /// Opens the database and does all jobs to work with the application (connect DatagRids, start web server, ...)
    /// </summary>
    /// <param name="dbPath">Path to the database (Access File)</param>
    private void OpenDatabase(string dbPath)
    {
      try
      {
        Logger.Info("Open DSVAlpin database: {dbpath}", dbPath);

        // Close database if it was already open
        if (_dataModel != null)
          CloseDatabase();

        // Open the database ...
        Database db = new Database();
        db.Connect(dbPath);

        // ... and create the corresponding data model
        _dataModel = new AppDataModel(db);
      }
      catch (Exception ex)
      {
        MessageBox.Show(string.Format("Die Datei konnte nicht geöffnet werden.\n\n{0}", ex.Message), "Fehler beim Öffnen", MessageBoxButton.OK, MessageBoxImage.Error);
        Logger.Error(ex, "during database loading");
      }

      if (_dataModel != null)
      {
        updateAppTitle();

        InitializeTiming();

        // Before the GUI, which shows the status of the live relay clients
        StartLiveRelays();

        // Connect all GUI lists and so on ...
        ConnectGUIToDataModel();

        // Restart DSVALpinServer (for having the lists on mobile devices)
        if (_alpinServer != null)
          _alpinServer.UseDataModel(_dataModel);

        _menuVM.SetDataModel(_dataModel);

        _mruList.AddFile(dbPath);
      }
    }

    /// <summary>
    /// Closes the data base and performs all shutdown operations (disconnect DatagRids, stop web server, ...)
    /// </summary>
    private void CloseDatabase()
    {
      _menuVM.SetDataModel(null);

      if (_alpinServer != null)
        _alpinServer.UseDataModel(null);

      StopLiveRelays();

      DisconnectGUIFromDataModel();

      DeInitializeTiming();

      if (_dataModel != null)
      {
        _dataModel.Close();
        _dataModel = null;
      }

      updateAppTitle();
    }

    private void updateAppTitle()
    {
      string dbFile = "keine Datei geöffnet";
      if (_dataModel != null)
      {
        dbFile = _dataModel.GetDB().GetDBPath();
      }

      // Change the Application Window to contain the opened DataBase
      this.Title = string.Format("{0} - {1}", _appTitle, dbFile);
    }

    /// <summary>
    /// Connects the GUI (e.g. Data Grids, ...) to the data model
    /// </summary>
    private void ConnectGUIToDataModel()
    {
      CompetitionUC competitionUC = new CompetitionUC(_dataModel, _liveTimingMeasurement, _liveRelays, cmbLiveTimingStatus);
      ucMainArea.Children.Add(competitionUC);
    }


    /// <summary>
    /// Disconnects the GUI (e.g. Data Grids, ...) from the data model
    /// </summary>
    private void DisconnectGUIFromDataModel()
    {
      ucMainArea.Children.Clear();
    }


    /// <summary>
    /// Starts the web backend for the mobile clients (e.g. for speaker)
    /// </summary>
    /// <remarks>
    /// Also triggers the display of the URL to use / the QR code for the mobile clients
    /// </remarks>
    private void StartDSVAlpinServer()
    {
      if (_alpinServer != null)
      {
        // Stop and re-create
        _alpinServer.Stop();
        _alpinServer = null;
      }

      _alpinServer = new DSVAlpin2HTTPServer(8081);
      if (!_alpinServer.Start())
        StopDSVAlpinServer(); // Stop Server again, if it could not been started

      if (_dataModel != null)
        _alpinServer.UseDataModel(_dataModel);

      DisplayURL();
    }

    /// <summary>
    /// Stops the web backend for the mobile clients (e.g. for speaker)
    /// </summary>
    private void StopDSVAlpinServer()
    {
      if (_alpinServer != null)
      {
        // Stop and re-create
        _alpinServer.Stop();
        _alpinServer = null;
      }

      DisplayURL();
    }

    /// <summary>
    /// Display of the URL to use / the QR code for the mobile clients
    /// </summary>
    /// <remarks>
    /// If the server is not running, the QR code will be removed and the label displays "not available".
    /// </remarks>
    private void DisplayURL()
    {
      imgQRCode.Source = QRCodeUtils.GetUrlQR(_alpinServer);
    }


    /// <summary>
    /// Starts publishing the live data of all races configured for the external live server
    /// </summary>
    private void StartLiveRelays()
    {
      StopLiveRelays();

      _liveRelays = new LiveRelayManager(_dataModel);
      _liveRelays.Changed += LiveRelays_Changed;
      _dataModel.CurrentRaceChanged += LiveRelays_CurrentRaceChanged;
      UpdateLiveRelayStatus();
    }

    private void StopLiveRelays()
    {
      if (_liveRelays != null)
      {
        _liveRelays.Changed -= LiveRelays_Changed;
        _dataModel.CurrentRaceChanged -= LiveRelays_CurrentRaceChanged;
        _liveRelays.Dispose();
        _liveRelays = null;
      }
      UpdateLiveRelayStatus();
    }

    private void LiveRelays_Changed(object sender, Race race)
    {
      Dispatcher.BeginInvoke(new Action(UpdateLiveRelayStatus));
    }

    private void LiveRelays_CurrentRaceChanged(object sender, AppDataModel.CurrentRaceEventArgs args)
    {
      UpdateLiveRelayStatus();
    }

    /// <summary>
    /// Shows the status of the selected race, like the status of the timing device next to it
    /// </summary>
    private void UpdateLiveRelayStatus()
    {
      Race race = _dataModel?.GetCurrentRace();
      LiveRelayClient client = _liveRelays?.Get(race);
      bool keyMissing = client == null && race != null && _liveRelays != null && LiveRelaySettings.Load(_dataModel.GetDB(), race).Enabled;

      bool visible = client != null || keyMissing;
      sbiLiveServer.Visibility = sepLiveServer.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
      if (!visible)
        return;

      if (client == null)
      {
        lblLiveServerStatus.Content = "Schlüssel fehlt";
        lblLiveServerStatus.ToolTip = "Der Verbindungsschlüssel fehlt oder kann auf diesem PC nicht gelesen werden; er wird im Reiter \"Live Timing\" des Rennens eingegeben.";
        lblLiveServerStatus.Background = Brushes.LightCoral;
        return;
      }

      lblLiveServerStatus.Content = LiveServerStatus.GetText(client);
      lblLiveServerStatus.ToolTip = string.IsNullOrEmpty(client.StatusMessage) ? client.ViewerUrl.AbsoluteUri : client.StatusMessage;
      switch (client.State)
      {
        case LiveRelayState.Connected: lblLiveServerStatus.Background = Brushes.LightGreen; break;
        case LiveRelayState.Connecting: lblLiveServerStatus.Background = Brushes.LightYellow; break;
        default: lblLiveServerStatus.Background = Brushes.LightCoral; break;
      }
    }


    /// <summary>
    /// Callback for the URL label / QRCode image to open the web browser
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void LblURL_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
      if (_alpinServer != null)
      {
        QRCodeDlg dlg = new QRCodeDlg(_alpinServer);
        dlg.Owner = Window.GetWindow(this);
        dlg.ShowDialog();
      }
    }


    #region LiveTiming

    ILiveTimeMeasurementDevice _timingDevice;
    LiveTimingMeasurement _liveTimingMeasurement;
    System.Timers.Timer _liveTimingStatusTimer;

    private void InitializeTiming()
    {
      _liveTimingMeasurement = new LiveTimingMeasurement(_dataModel, Properties.Settings.Default.AutoAddParticipants);
      _liveTimingMeasurement.LiveTimingMeasurementOnlineStatusChanged += liveTimingMeasurement_LiveTimingMeasurementOnlineStatusChanged;

      lblTimingDevice.DataContext = _liveTimingMeasurement.TimingDeviceStatus;

      _liveTimingStatusTimer = new System.Timers.Timer(300);
      _liveTimingStatusTimer.Elapsed += UpdateLiveTimingDeviceStatus;
      _liveTimingStatusTimer.AutoReset = true;
      _liveTimingStatusTimer.Enabled = true;

      Properties.Settings.Default.PropertyChanged += SettingChangingHandler;

      InitializeTimingDevice();
    }

    private void liveTimingMeasurement_LiveTimingMeasurementOnlineStatusChanged(object sender, StatusType status)
    {
      if (status == StatusType.Error_GotOffline)
      {
        var sound = new SoundPlayer(System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("RaceHorology.resources.error_offline.wav"));
        sound.Play();
      }
    }

    private void DeInitializeTiming()
    {
      Properties.Settings.Default.PropertyChanged -= SettingChangingHandler;

      if (_liveTimingStatusTimer != null)
        _liveTimingStatusTimer.Elapsed -= UpdateLiveTimingDeviceStatus;

      DeInitializeTimingDevice();

      _liveTimingStatusTimer = null;
      _liveTimingMeasurement = null;
    }

    private void InitializeTimingDevice()
    {
      if (_timingDevice != null)
        throw new Exception("timing device already initialized");

      string dumpDir = null;
      if (Properties.Settings.Default.TimingDevice_Debug_Dump)
        dumpDir = _dataModel.GetDB().GetDBPathDirectory();

      ILiveTimeMeasurementDevice newTimingDevice = null;
      if (Properties.Settings.Default.TimingDevice_Type.Contains("ALGE TdC"))
      {
        newTimingDevice = new ALGETdC8001TimeMeasurement(Properties.Settings.Default.TimingDevice_Port, Properties.Settings.Default.TimingDevice_PortBitRate, dumpDir);
      }
      else if (Properties.Settings.Default.TimingDevice_Type.Contains("ALGE Timy (via USB)"))
      {
        newTimingDevice = new RHAlgeTimyUSB.AlgeTimyUSB();
      }
      else if (Properties.Settings.Default.TimingDevice_Type.Contains("Alpenhunde"))
      {
        var hostname = Properties.Settings.Default.TimingDevice_Url;
        newTimingDevice = new TimingDeviceAlpenhunde(hostname);
      }
      else if (Properties.Settings.Default.TimingDevice_Type.Contains("Racetime 2"))
      {
        newTimingDevice = new MicrogateV1TimeMeasurement(Properties.Settings.Default.TimingDevice_Port, Properties.Settings.Default.TimingDevice_PortBitRate, dumpDir);
      }
      else if (Properties.Settings.Default.TimingDevice_Type.Contains("Microgate"))
      {
        newTimingDevice = new MicrogateV2TimeMeasurement(Properties.Settings.Default.TimingDevice_Port, Properties.Settings.Default.TimingDevice_PortBitRate, dumpDir);
      }

      if (newTimingDevice != null)
      {
        // Cleanup old devices
        if (_timingDevice != null)
        {
          _liveTimingMeasurement.RemoveTimingDevice(_timingDevice);
          _liveTimingMeasurement.SetLiveDateTimeProvider(null);
        }

        // Create new devices
        _liveTimingMeasurement.AddTimingDevice(newTimingDevice, true);

        if (newTimingDevice is ILiveDateTimeProvider)
          _liveTimingMeasurement.SetLiveDateTimeProvider(newTimingDevice as ILiveDateTimeProvider);

        _timingDevice = newTimingDevice;
        _timingDevice.Start();
      }
    }

    private void DeInitializeTimingDevice()
    {
      if (_timingDevice != null)
      {
        _liveTimingMeasurement.RemoveTimingDevice(_timingDevice);
        _liveTimingMeasurement.SetLiveDateTimeProvider(null);

        _timingDevice.Stop();
        _timingDevice = null;
      }
    }


    private void ReInitializeTimingDevice()
    {
      DeInitializeTimingDevice();
      InitializeTimingDevice();
    }


    private void SettingChangingHandler(object sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
      switch (e.PropertyName)
      {
        case "AutoAddParticipants":
          if (_liveTimingMeasurement != null)
            _liveTimingMeasurement.AutoAddParticipants = Properties.Settings.Default.AutoAddParticipants;
          break;
        case "TimingDevice_Port":
        case "TimingDevice_PortBitRate":
        case "TimingDevice_Type":
        case "TimingDevice_Url":
        case "TimingDevice_Debug_Dump":
          ReInitializeTimingDevice();
          break;
        default:
          break;
      }
    }


    private void btnTimingDeviceStartStop_Click(object sender, RoutedEventArgs e)
    {
      if (_liveTimingMeasurement == null)
        return;

      var timingDevice = _liveTimingMeasurement.LiveTimingDevice;
      if (timingDevice == null)
        return;

      if (timingDevice.IsStarted)
        timingDevice.Stop();
      else
        timingDevice.Start();
    }


    private void UpdateLiveTimingDeviceStatus(object sender, System.Timers.ElapsedEventArgs e)
    {
      bool timingDeviceOnline = false;
      var timingDevice = _liveTimingMeasurement != null ? _liveTimingMeasurement.LiveTimingDevice : null;
      var dateTimeProvider = _liveTimingMeasurement != null ? _liveTimingMeasurement.LiveDateTimeProvider : null;

      string str = "---";
      if (timingDevice != null && dateTimeProvider != null)
      {
        str = timingDevice.GetDeviceInfo().PrettyName + " (" + timingDevice.GetStatusInfo() + ", " + dateTimeProvider.GetCurrentDayTime().ToString(@"hh\:mm\:ss") + ")";
        timingDeviceOnline = timingDevice.OnlineStatus == StatusType.Online;
      }

      Application.Current.Dispatcher.Invoke(() =>
      {
        lblTimingDevice.Content = str;
        btnTimingDeviceStartStop.Content = timingDeviceOnline ? "Trennen" : "Verbinden";
        btnTimingDeviceDebug.IsEnabled = timingDevice != null;
      });
    }

    #endregion

    private void LogoRH_png_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
      System.Diagnostics.Process.Start("http://www.race-horology.com");
    }

    private void btnTimingDeviceDebug_Click(object sender, RoutedEventArgs e)
    {
      if (_timingDevice == null)
      {
        MessageBox.Show("Zeitmessgerät nicht verfügbar.", "Protokoll", MessageBoxButton.OK, MessageBoxImage.Information);
        return;
      }


      TimingDeviceBaseUC debugUC = null;
      if (_timingDevice is TimingDeviceAlpenhunde alpenhundeTimingDevice)
      {
        debugUC = new TimingDeviceAlpenhundeUC();
        debugUC.Init(alpenhundeTimingDevice);
      }
      else if (_timingDevice is ILiveTimeMeasurementDeviceDebugInfo debugableTimingDevice)
      {
        debugUC = new TimingDeviceDebugUC();
        debugUC.Init(debugableTimingDevice);
      }
      if (debugUC != null)
      {
        var deviceDlg = new TimingDeviceDlg(debugUC);
        deviceDlg.Show();
      }

    }

    struct ExportConfig
    {
      public string Name;
      public Func<Race, string> ExportFunc;
    };

    private void configureEpxortMenu(MenuItem menuExport)
    {
      List<ExportConfig> exportConfigs = new List<ExportConfig> {
        { new ExportConfig { Name = "DSV (XML Format)", ExportFunc = ExportUI.ExportDsv } },
        { new ExportConfig { Name = "RaceEngine (ZIP Format)", ExportFunc = ExportUI.ExportRaceEngine } },
        { new ExportConfig { Name = "rennmeldung.de", ExportFunc = ExportUI.ExportDsvAlpin } },
        { new ExportConfig { Name = "Excel", ExportFunc = ExportUI.ExportXLSX } },
        { new ExportConfig { Name = "CSV", ExportFunc = ExportUI.ExportCSV } },
        { new ExportConfig { Name = "DSV-Alpin (altes Format)", ExportFunc = ExportUI.ExportDsvAlpin } },
      };

      foreach (var config in exportConfigs)
      {
        MenuItem subMenu = new MenuItem();
        subMenu.Header = config.Name;
        subMenu.Tag = config;
        subMenu.Click += exportMenu_Click;
        menuExport.Items.Add(subMenu);
      }
    }

    private void exportMenu_Click(object sender, RoutedEventArgs e)
    {
      MenuItem menu_item = sender as MenuItem;
      if (menu_item != null && menu_item.Tag != null)
      {
        var race = _dataModel.GetCurrentRace();
        ExportConfig exportConfig = (ExportConfig)menu_item.Tag;
        if (race != null)
        {
          var exportedFile = exportConfig.ExportFunc(race);
          if (exportedFile != null)
          {
            var dlg = new ExportResultDlg(String.Format("Export - {0}", exportConfig.Name), exportedFile, string.Format("Der Export war erfolgreich."));
            dlg.Owner = Window.GetWindow(this);
            dlg.ShowDialog();
          }
        }
      }
    }
  }


  public class MainWindowMenuVM : INotifyPropertyChanged
  {
    AppDataModel _dm;

    bool _hasActiveRace = false;
    bool _hasDataLoaded = false;

    public void SetDataModel(AppDataModel dm)
    {
      if (_dm != null)
      {
        _dm.CurrentRaceChanged -= onCurrentRaceChanged;
      }

      _dm = dm;

      if (_dm != null)
      {
        _dm.CurrentRaceChanged += onCurrentRaceChanged;
      }

      HasDataLoaded = _dm != null;

      onCurrentRaceChanged(null, null);
    }


    private void onCurrentRaceChanged(object sender, AppDataModel.CurrentRaceEventArgs args)
    {
      HasActiveRace = _dm?.GetCurrentRace() != null;
    }

    public bool HasActiveRace
    {
      get { return _hasActiveRace; }
      private set { _hasActiveRace = value; NotifyPropertyChanged(); }
    }

    public bool HasDataLoaded
    {
      get { return _hasDataLoaded; }
      private set { _hasDataLoaded = value; NotifyPropertyChanged(); }
    }

    public event PropertyChangedEventHandler PropertyChanged;
    // This method is called by the Set accessor of each property.
    // The CallerMemberName attribute that is applied to the optional propertyName
    // parameter causes the property name of the caller to be substituted as an argument.
    private void NotifyPropertyChanged([CallerMemberName] String propertyName = "")
    {
      PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
  }
}
