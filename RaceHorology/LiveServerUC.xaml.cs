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

using Microsoft.Win32;
using RaceHorologyLib;
using System;
using System.Windows;
using System.Windows.Controls;

namespace RaceHorology
{
  /// <summary>
  /// Settings and status of the external live server for one race (tab "Live Timing")
  /// </summary>
  public partial class LiveServerUC : UserControl
  {
    AppDataModel _dm;
    Race _race;
    LiveRelayManager _manager;
    LiveRelaySettings _settings;

    public LiveServerUC()
    {
      InitializeComponent();

      txtKey.TextChanged += (s, e) =>
      {
        LiveRelayConnectionKey key;
        if (LiveRelayConnectionKey.TryParse(txtKey.Text, out key))
          showViewerUrl(key.EventUrl.AbsoluteUri);
      };

      // Tab contents are unloaded when another tab is selected
      Loaded += (s, e) =>
      {
        if (_manager != null)
        {
          _manager.Changed += OnManagerChanged;
          updateStatus();
        }
      };
      Unloaded += (s, e) =>
      {
        if (_manager != null)
          _manager.Changed -= OnManagerChanged;
      };
    }

    public void Init(AppDataModel dm, Race race, LiveRelayManager manager)
    {
      _dm = dm;
      _race = race;
      _manager = manager;
      if (IsLoaded)
        _manager.Changed += OnManagerChanged;

      loadSettings();
    }


    void loadSettings()
    {
      _settings = LiveRelaySettings.Load(_dm.GetDB(), _race);

      txtKey.Text = string.Empty;
      chkEnabled.IsChecked = _settings.Enabled;
      if (_settings.ConnectionKeyUnreadable)
        lblKeyHint.Text = "Der gespeicherte Schlüssel kann von diesem Windows-Benutzer nicht gelesen werden (z. B. Datei von einem anderen PC). Bitte erneut einfügen.";
      else if (!string.IsNullOrEmpty(_settings.ConnectionKey))
        lblKeyHint.Text = "Ein Schlüssel ist gespeichert. Zum Ändern einen neuen Schlüssel einfügen.";
      else
        lblKeyHint.Text = "Noch kein Schlüssel gespeichert.";

      showViewerUrl(_settings.ViewerUrl);
      updateStatus();
    }

    void showViewerUrl(string url)
    {
      txtViewerUrl.Text = string.IsNullOrEmpty(url) ? "–" : url;
      lnkViewerUrl.IsEnabled = !string.IsNullOrEmpty(url);
      btnSaveQRCode.IsEnabled = !string.IsNullOrEmpty(url);
      imgQRCode.Source = QRCodeUtils.GetUrlQR(url);
    }

    void OnManagerChanged(object sender, Race race)
    {
      if (race == _race)
        Dispatcher.BeginInvoke(new Action(updateStatus));
    }

    void updateStatus()
    {
      var client = _manager?.Get(_race);
      if (client == null)
      {
        txtStatus.Text = _settings != null && _settings.Enabled ? "Schlüssel fehlt" : "nicht aktiv";
        return;
      }

      string message = client.StatusMessage;
      txtStatus.Text = LiveServerStatus.GetText(client) + (string.IsNullOrEmpty(message) ? "" : " – " + message);
    }


    private void lnkViewerUrl_Click(object sender, RoutedEventArgs e)
    {
      if (txtViewerUrl.Text.StartsWith("http", System.StringComparison.OrdinalIgnoreCase))
        System.Diagnostics.Process.Start(txtViewerUrl.Text);
    }

    private void btnSaveQRCode_Click(object sender, RoutedEventArgs e)
    {
      string url = txtViewerUrl.Text;
      if (!url.StartsWith("http", System.StringComparison.OrdinalIgnoreCase))
        return;

      var dlg = new SaveFileDialog
      {
        Filter = "PNG-Bild|*.png",
        DefaultExt = ".png",
        FileName = string.Format("QR-Code {0}.png", _race)
      };
      if (dlg.ShowDialog(Window.GetWindow(this)) != true)
        return;

      try
      {
        QRCodeUtils.SaveUrlQRAsPng(url, dlg.FileName);
      }
      catch (Exception ex)
      {
        MessageBox.Show(Window.GetWindow(this), "Der QR-Code konnte nicht gespeichert werden.\n\n" + ex.Message,
          "Externer Live-Server", MessageBoxButton.OK, MessageBoxImage.Exclamation);
      }
    }

    private void btnRemoveKey_Click(object sender, RoutedEventArgs e)
    {
      if (MessageBox.Show(Window.GetWindow(this), "Soll der Verbindungsschlüssel dieses Rennens entfernt werden? Die Live-Daten werden dann nicht mehr gesendet.",
        "Schlüssel entfernen", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
        return;

      _settings.ClearConnectionKey();
      _settings.Enabled = false;
      _settings.Save(_dm.GetDB(), _race);
      _manager.Apply(_race);
      loadSettings();
    }

    private void btnApply_Click(object sender, RoutedEventArgs e)
    {
      string newKey = txtKey.Text.Trim();
      LiveRelayConnectionKey key;
      if (newKey.Length > 0 && !LiveRelayConnectionKey.TryParse(newKey, out key))
      {
        MessageBox.Show(Window.GetWindow(this), "Der eingegebene Verbindungsschlüssel ist ungültig. Er beginnt mit \"" + LiveRelayConnectionKey.Prefix + "\" und wird vom Betreiber des Live-Servers erzeugt.",
          "Externer Live-Server", MessageBoxButton.OK, MessageBoxImage.Warning);
        return;
      }

      if (newKey.Length > 0)
        _settings.ConnectionKey = newKey;

      if (chkEnabled.IsChecked == true && string.IsNullOrEmpty(_settings.ConnectionKey))
      {
        MessageBox.Show(Window.GetWindow(this), "Zum Senden der Live-Daten wird ein Verbindungsschlüssel benötigt.",
          "Externer Live-Server", MessageBoxButton.OK, MessageBoxImage.Warning);
        return;
      }

      _settings.Enabled = chkEnabled.IsChecked == true;
      _settings.Save(_dm.GetDB(), _race);
      _manager.Apply(_race);
      loadSettings();
    }
  }


  public static class LiveServerStatus
  {
    public static string GetText(LiveRelayClient client)
    {
      switch (client.State)
      {
        case LiveRelayState.Connecting: return "verbinde …";
        case LiveRelayState.Connected: return string.Format("verbunden ({0} Zuschauer)", client.Viewers);
        case LiveRelayState.Disconnected: return "keine Verbindung";
        case LiveRelayState.Unauthorized: return "Schlüssel ungültig";
        case LiveRelayState.Replaced: return "von anderer Instanz übernommen";
        default: return "aus";
      }
    }
  }
}
