using RaceHorologyLib;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace RaceHorology
{
  /// <summary>
  /// Interaction logic for RaceConfigurationTeamUC.xaml
  /// </summary>
  public partial class RaceConfigurationTeamUC : UserControl
  {
    TeamRaceResultConfig _config;
    bool _loading;
    double _racePointsFactor;

    public void SetRacePointsFactor(double factor)
    {
      _racePointsFactor = factor;
      updateHint();
    }
    private readonly System.Collections.ObjectModel.ObservableCollection<PlacementPointRow> _placement =
      new System.Collections.ObjectModel.ObservableCollection<PlacementPointRow>();
    public class PlacementPointRow
    {
      public int Rank { get; set; }
      private string _value = "0";
      public string Value
      {
        get => _value;
        set
        {
          if (!double.TryParse(value, out double points) || !(points >= 0) || double.IsInfinity(points) || points > 1000000)
            throw new ArgumentException("Punkte müssen zwischen 0 und 1000000 liegen.");
          _value = value;
        }
      }
    }
    private void addRank_Click(object sender, RoutedEventArgs e)
    {
      if (_placement.Count < 200) _placement.Add(new PlacementPointRow { Rank = _placement.Count + 1, Value = "0" });
    }
    private void removeRank_Click(object sender, RoutedEventArgs e)
    {
      if (_placement.Count > 1) _placement.RemoveAt(_placement.Count - 1);
    }
    private bool timeMode => selected(cmbMode, PointOrTime.Time) == PointOrTime.Time || selected(cmbMode, PointOrTime.Time) == PointOrTime.Deficit;

    public RaceConfigurationTeamUC()
    {
      InitializeComponent();
      dgPlacement.ItemsSource = _placement;
      add(cmbMode, "Zeit", PointOrTime.Time);
      add(cmbMode, "Rennpunkte", PointOrTime.RacePoints);
      add(cmbMode, "Platzierungspunkte gesamt", PointOrTime.PlacementPoints);
      add(cmbMode, "Platzierungspunkte je Lauf", PointOrTime.PlacementPointsPerRun);
      add(cmbRunSelection, "Einmal nach Punktesumme", TeamRunSelection.FixedMembers);
      add(cmbRunSelection, "Je Lauf neu", TeamRunSelection.PerRun);
      cmbRunSelection.SelectionChanged += (sender, e) => updateHint();
      add(cmbMode, "Rückstand", PointOrTime.Deficit);
      add(cmbReferenceScope, "Ohne Unterteilung", TeamReferenceScope.Overall);
      add(cmbReferenceScope, "Klasse", TeamReferenceScope.Class);
      add(cmbReferenceScope, "Gruppe", TeamReferenceScope.Group);
      add(cmbReferenceScope, "Kategorie", TeamReferenceScope.Category);
      add(cmbReferenceScope, "Mannschaftsgruppe", TeamReferenceScope.TeamGroup);

      cmbMode.SelectionChanged += (sender, e) => updateHint();
      for (int i = 1; i <= 20; i++)
      {
        cmbTeamSize.Items.Add(new CBItem { Text = i.ToString(), Value = i });
        cmbMinSize.Items.Add(new CBItem { Text = i.ToString(), Value = i });
      }
      add(cmbQuotaFailure, "Nicht werten", TeamQuotaFailure.NoRanking);
      add(cmbQuotaFailure, "Einmalige Strafe", TeamQuotaFailure.FixedPenalty);
      add(cmbQuotaFailure, "Trotzdem werten", TeamQuotaFailure.PreferQuota);
      add(cmbGenderMode, "Beliebig", TeamGenderMode.Any);
      add(cmbGenderMode, "Gemischt", TeamGenderMode.Mixed);
      add(cmbGenderMode, "Nur weiblich", TeamGenderMode.Women);
      add(cmbGenderMode, "Nur männlich", TeamGenderMode.Men);
      add(cmbTieBreak, "Gleicher Rang", TeamTieBreak.SharedRank);
      add(cmbTieBreak, "Bestes Einzelergebnis", TeamTieBreak.BestIndividual);
      add(cmbTieBreak, "Beste Frau, dann Mann", TeamTieBreak.BestWomanThenMan);
      cmbMinSize.SelectionChanged += (sender, e) =>
      {
        if (!_loading && selected(cmbMinSize, 3) > selected(cmbTeamSize, 3))
          cmbTeamSize.SelectCBItem(selected(cmbMinSize, 3));
        updateHint();
      };
      cmbTeamSize.SelectionChanged += (sender, e) =>
      {
        if (!_loading && selected(cmbMinSize, 3) > selected(cmbTeamSize, 3))
          cmbMinSize.SelectCBItem(selected(cmbTeamSize, 3));
        ensureQuotaFits();
        updateHint();
      };
      cmbGenderMode.SelectionChanged += (sender, e) => { ensureQuotaFits(); updateHint(); };
      cmbPenaltySex.SelectionChanged += (sender, e) => updateHint();
      cmbQuotaFailure.SelectionChanged += (sender, e) =>
      {
        if (!_loading && selected(cmbQuotaFailure, TeamQuotaFailure.NoRanking) == TeamQuotaFailure.FixedPenalty
          && !validPenalty(out _))
          txtPenaltyTime.Text = "10";
        updateHint();
      };
      txtPenaltyTime.TextChanged += (sender, e) => updateHint();
      txtPenaltyTime.LostFocus += (sender, e) =>
      {
        if (selected(cmbQuotaFailure, TeamQuotaFailure.NoRanking) == TeamQuotaFailure.FixedPenalty && !validPenalty(out _))
          txtPenaltyTime.Text = string.Format("{0}", 10);
      };
      SetConfig(null);
    }

    private static void add(ComboBox combo, string text, object value)
      => combo.Items.Add(new CBItem { Text = text, Value = value });

    private T selected<T>(ComboBox combo, T fallback)
      => combo.SelectedItem is CBItem item && item.Value is T value ? value : fallback;

    private bool validPenalty(out double seconds)
      => double.TryParse(txtPenaltyTime.Text, out seconds) && !double.IsNaN(seconds)
        && !double.IsInfinity(seconds) && seconds > 0 && seconds <= (timeMode ? 86400 : 1000000);

    private void ensureQuotaFits()
    {
      if (_loading || selected(cmbGenderMode, TeamGenderMode.Any) != TeamGenderMode.Mixed) return;
      _loading = true;
      int max = Math.Max(2, selected(cmbTeamSize, 3));
      cmbTeamSize.SelectCBItem(max);
      populateQuotaChoices(max, Math.Min(Math.Max(1, selected(cmbPenaltySex, 1)), max / 2), false);
      _loading = false;
    }

    private void populateQuotaChoices(int max, int selectedQuota, bool preserveLegacy)
    {
      int limit = Math.Max(1, max / 2);
      cmbPenaltySex.Items.Clear();
      for (int i = 1; i <= limit; i++)
        add(cmbPenaltySex, i.ToString(), i);
      if (preserveLegacy && selectedQuota > limit)
        add(cmbPenaltySex, selectedQuota + " (Altwert)", selectedQuota);
      cmbPenaltySex.SelectCBItem(preserveLegacy ? selectedQuota : Math.Min(selectedQuota, limit));
    }

    private void updateHint()
    {
      if (_loading) return;
      var mode = selected(cmbMode, PointOrTime.Time);
      bool isPlacement = mode == PointOrTime.PlacementPoints || mode == PointOrTime.PlacementPointsPerRun;
      boxPlacement.Visibility = isPlacement ? Visibility.Visible : Visibility.Collapsed;
      bool showReference = isPlacement || mode == PointOrTime.Deficit || mode == PointOrTime.RacePoints;
      var target = isPlacement ? panelPlacementOptions : panelMainOptions;
      if (!showReference || panelReferenceScope.Parent != target)
      {
        (panelReferenceScope.Parent as Panel)?.Children.Remove(panelReferenceScope);
        if (showReference) target.Children.Insert(isPlacement ? 0 : 1, panelReferenceScope);
      }
      panelReferenceScope.Visibility = showReference ? Visibility.Visible : Visibility.Collapsed;
      panelRunSelection.Visibility = mode == PointOrTime.PlacementPointsPerRun ? Visibility.Visible : Visibility.Collapsed;
      lblReferenceScope.Text = mode == PointOrTime.Deficit ? "Rückstand innerhalb:" : mode == PointOrTime.RacePoints ? "Rennpunkte berechnen pro:" : "Punktevergabe nach Rang in:";
      lblPenaltyTime.Text = timeMode ? "Strafsekunden (je Team):" : "Strafpunkte (je Team):";
      bool mixed = selected(cmbGenderMode, TeamGenderMode.Any) == TeamGenderMode.Mixed;
      var failure = selected(cmbQuotaFailure, TeamQuotaFailure.NoRanking);
      bool penalty = mixed && failure == TeamQuotaFailure.FixedPenalty;
      boxQuota.Visibility = mixed ? Visibility.Visible : Visibility.Collapsed;
      panelPenaltyTime.Visibility = penalty ? Visibility.Visible : Visibility.Collapsed;
      txtQuotaHint.Text = failure == TeamQuotaFailure.NoRanking
        ? "Die Mindestzahl muss bei Frauen und Männern erreicht werden."
        : failure == TeamQuotaFailure.FixedPenalty
          ? (timeMode ? "Strafzeit wird einmal je wertbarer Mannschaft addiert." : "Strafpunkte verschlechtern das Ergebnis einmal je Mannschaft.")
          : "Gemischt wird bevorzugt; andernfalls bleibt die Mannschaft ohne Strafe wertbar.";
      int min = selected(cmbMinSize, 3), max = selected(cmbTeamSize, 3);
      int sex = selected(cmbPenaltySex, 1);
      txtConfigHint.Text = mixed && 2 * sex > max ? "Geschlechterquote bei dieser Maximalzahl nicht erreichbar. Bitte Einstellungen prüfen."
        : penalty && !validPenalty(out _) ? "Bitte einen gültigen positiven Strafwert eingeben."
        : min != max ? "Mehr gewertete Läufer zuerst; Ergebnisse nur bei gleicher Anzahl vergleichen."
        : "";
      if (mode == PointOrTime.RacePoints)
      {
        var reason = RaceConfigurationValidator.RacePointsUnavailableReason(_racePointsFactor);
        txtConfigHint.Text += (txtConfigHint.Text.Length == 0 ? "" : "\n")
          + (reason ?? $"Rennpunkte aus Rückstand zur Rennbestzeit (F: {_racePointsFactor:0.##}); ohne Listenzuschlag.");
      }
      if (isPlacement)
        txtConfigHint.Text += (txtConfigHint.Text.Length == 0 ? "" : "\n") + "Punkte nach Rang in der Bezugswertung; mehr ist besser.";
      if (mode == PointOrTime.PlacementPointsPerRun)
        txtConfigHint.Text += "\nGültige Laufpunkte bleiben bei späterem Ausfall erhalten. "
          + (selected(cmbRunSelection, TeamRunSelection.FixedMembers) == TeamRunSelection.PerRun
            ? "Mindestzahl und Quote je Lauf; Strafe einmal je Mannschaft." : "Mannschaft einmal nach der Summe der Laufpunkte auswählen.");
    }

    public TeamRaceResultConfig GetConfig()
    {
      var cfg = new TeamRaceResultConfig { Modus = selected(cmbMode, PointOrTime.Time), Title = txtTitle.Text, ReferenceScope = selected(cmbReferenceScope, TeamReferenceScope.Overall), RunSelection = selected(cmbRunSelection, TeamRunSelection.FixedMembers) };
      dgPlacement.CommitEdit(DataGridEditingUnit.Cell, true);
      dgPlacement.CommitEdit(DataGridEditingUnit.Row, true);
      cfg.PlacementPoints = _placement.Select(row =>
        double.TryParse(row.Value, out double value) && value >= 0 && !double.IsInfinity(value) && value <= 1000000 ? value
          : (_config?.PlacementPoints != null && row.Rank <= _config.PlacementPoints.Length ? _config.PlacementPoints[row.Rank - 1] : 0)).ToArray();
      cfg.NumberOfMembersMax = selected(cmbTeamSize, 3);
      cfg.NumberOfMembersMin = Math.Min(cfg.NumberOfMembersMax, selected(cmbMinSize, 3));
      cfg.GenderMode = selected(cmbGenderMode, TeamGenderMode.Any);
      cfg.TieBreak = selected(cmbTieBreak, TeamTieBreak.SharedRank);
      cfg.QuotaFailure = selected(cmbQuotaFailure, TeamQuotaFailure.NoRanking);
      cfg.Penalty_NumberOfMembersMinDifferentSex = cfg.GenderMode == TeamGenderMode.Mixed ? selected(cmbPenaltySex, 1) : 0;
      double penalty = cfg.GenderMode == TeamGenderMode.Mixed && cfg.QuotaFailure == TeamQuotaFailure.FixedPenalty
        ? (validPenalty(out double amount) ? amount : 10) : 0;
      cfg.Penalty_TimeInSeconds = timeMode ? penalty : 0;
      cfg.Penalty_Points = timeMode ? 0 : penalty;
      return cfg;
    }

    public void SetConfig(TeamRaceResultConfig config)
    {
      _loading = true;
      _config = config;
      config = config ?? new TeamRaceResultConfig { Modus = PointOrTime.Time, NumberOfMembersMax = 3 };
      var legacy = cmbMode.Items.OfType<CBItem>().FirstOrDefault(i => Equals(i.Value, PointOrTime.Points));
      if (config.Modus == PointOrTime.Points && legacy == null)
        add(cmbMode, "Punkte (Altregel)", PointOrTime.Points);
      else if (config.Modus != PointOrTime.Points && legacy != null)
        cmbMode.Items.Remove(legacy);
      cmbMode.SelectCBItem(config.Modus);
      if (!cmbRunSelection.SelectCBItem(config.RunSelection)) cmbRunSelection.SelectedIndex = 0;
      if (!cmbReferenceScope.SelectCBItem(config.ReferenceScope)) cmbReferenceScope.SelectedIndex = 0;
      txtTitle.Text = config.DisplayTitle;
      _placement.Clear();
      foreach (var value in config.PlacementPoints ?? new TeamRaceResultConfig().PlacementPoints)
        _placement.Add(new PlacementPointRow { Rank = _placement.Count + 1, Value = (value >= 0 && value <= 1000000 ? value : 0).ToString() });
      if (!cmbTeamSize.SelectCBItem(config.Maximum)) cmbTeamSize.SelectedIndex = 2;
      if (!cmbMinSize.SelectCBItem(config.Minimum)) cmbMinSize.SelectedIndex = cmbTeamSize.SelectedIndex;
      // Old "Any + minimum" is the same rule as a mixed team with a quota.
      var mode = config.GenderMinimum > 0 ? TeamGenderMode.Mixed : config.GenderMode;
      if (!cmbGenderMode.SelectCBItem(mode)) cmbGenderMode.SelectedIndex = 0;
      if (!cmbTieBreak.SelectCBItem(config.TieBreak)) cmbTieBreak.SelectedIndex = 0;
      populateQuotaChoices(config.Maximum, Math.Max(1, config.GenderMinimum), true);
      var failure = config.GenderMinimum > 0 ? config.EffectiveQuotaFailure : TeamQuotaFailure.NoRanking;
      if (!cmbQuotaFailure.SelectCBItem(failure)) cmbQuotaFailure.SelectedIndex = 0;
      txtPenaltyTime.Text = string.Format("{0}", timeMode ? (config.ValidPenaltyTime ? config.Penalty_TimeInSeconds : 10) : (config.ValidPenaltyPoints ? config.Penalty_Points : 10));
      _loading = false;
      updateHint();
    }
  }
}
