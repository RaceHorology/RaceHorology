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

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using static RaceHorologyLib.RunResult;

namespace RaceHorologyLib
{
  public enum PointOrTime { Points, Time, RacePoints, PlacementPoints, Deficit, PlacementPointsPerRun }
  public enum TeamRunSelection { FixedMembers, PerRun }
  public enum TeamReferenceScope { Overall, Class, Group, Category, TeamGroup }
  public enum TeamGenderMode { Any, Mixed, Women, Men }
  public enum TeamQuotaFailure { Legacy, NoRanking, FixedPenalty, PreferQuota }
  public enum TeamTieBreak { SharedRank, BestIndividual, BestWomanThenMan }

  public class TeamRaceResultConfig
  {
    public PointOrTime Modus;
    public TeamReferenceScope ReferenceScope;
    public TeamRunSelection RunSelection;
    [Newtonsoft.Json.JsonIgnore]
    public bool IsPlacementPoints => Modus == PointOrTime.PlacementPoints || Modus == PointOrTime.PlacementPointsPerRun;
    [Newtonsoft.Json.JsonIgnore]
    public bool IsTimeMode => Modus == PointOrTime.Time || Modus == PointOrTime.Deficit;
    [Newtonsoft.Json.JsonIgnore]
    public bool HasPossiblePenalty => GenderMinimum > 0 && EffectiveQuotaFailure == TeamQuotaFailure.FixedPenalty
      && (IsTimeMode ? ValidPenaltyTime : ValidPenaltyPoints);
    [Newtonsoft.Json.JsonIgnore]
    public string ReferenceScopeLabel => ReferenceScope == TeamReferenceScope.Class ? "Klasse"
      : ReferenceScope == TeamReferenceScope.Group ? "Gruppe" : ReferenceScope == TeamReferenceScope.Category ? "Kategorie"
      : ReferenceScope == TeamReferenceScope.TeamGroup ? "Mannschaftsgruppe" : "Ohne Unterteilung";
    public string Title = "Mannschaftswertung";
    public double[] PlacementPoints = { 15, 12, 10, 8, 6, 5, 4, 3, 2, 1 };
    [Newtonsoft.Json.JsonIgnore]
    public string DisplayTitle => string.IsNullOrWhiteSpace(Title) ? "Mannschaftswertung" : Title.Trim();
    [Newtonsoft.Json.JsonIgnore]
    public bool ValidPenaltyPoints => Penalty_Points > 0 && !double.IsInfinity(Penalty_Points);
    [Newtonsoft.Json.JsonIgnore]
    public bool HigherPointsWin => IsPlacementPoints || Modus == PointOrTime.Points;
    public double PointsForPosition(int position) => PlacementPoints != null && position > 0 && position <= PlacementPoints.Length
      && PlacementPoints[position - 1] >= 0 && !double.IsInfinity(PlacementPoints[position - 1]) ? PlacementPoints[position - 1] : 0;

    public int NumberOfMembersMin;
    public int NumberOfMembersMax;

    public int Penalty_NumberOfMembersMinDifferentSex;
    public double Penalty_TimeInSeconds;
    public double Penalty_Points;
    public TeamGenderMode GenderMode;
    public TeamTieBreak TieBreak;
    // Legacy is the default for configurations saved before this field existed.
    public TeamQuotaFailure QuotaFailure;

    [Newtonsoft.Json.JsonIgnore]
    public TeamQuotaFailure EffectiveQuotaFailure => QuotaFailure == TeamQuotaFailure.Legacy
      ? ((IsTimeMode ? ValidPenaltyTime : ValidPenaltyPoints)
          ? TeamQuotaFailure.FixedPenalty : TeamQuotaFailure.PreferQuota)
      : QuotaFailure;

    [Newtonsoft.Json.JsonIgnore]
    public bool ValidPenaltyTime => !double.IsNaN(Penalty_TimeInSeconds)
      && !double.IsInfinity(Penalty_TimeInSeconds) && Penalty_TimeInSeconds > 0 && Penalty_TimeInSeconds <= 86400;


    [Newtonsoft.Json.JsonIgnore]
    public int Maximum => Math.Max(1, NumberOfMembersMax);
    [Newtonsoft.Json.JsonIgnore]
    public int Minimum => NumberOfMembersMin <= 0 ? Maximum : Math.Min(Maximum, NumberOfMembersMin);
    [Newtonsoft.Json.JsonIgnore]
    public int GenderMinimum => GenderMode == TeamGenderMode.Mixed
      ? Math.Max(1, Penalty_NumberOfMembersMinDifferentSex)
      : GenderMode == TeamGenderMode.Any && QuotaFailure == TeamQuotaFailure.Legacy
        ? Math.Max(0, Penalty_NumberOfMembersMinDifferentSex) : 0;

    public TeamRaceResultConfig Copy()
    {
      var copy = (TeamRaceResultConfig)MemberwiseClone();
      copy.PlacementPoints = PlacementPoints?.ToArray();
      return copy;
    }
    public static bool AreEqual(TeamRaceResultConfig a, TeamRaceResultConfig b)
    {
      if (a == null || b == null) return a == b;
      if ((a.IsPlacementPoints || a.Modus == PointOrTime.Deficit || a.Modus == PointOrTime.RacePoints) && a.ReferenceScope != b.ReferenceScope) return false;
      if (a.Modus == PointOrTime.PlacementPointsPerRun && a.RunSelection != b.RunSelection) return false;
      if (a.DisplayTitle != b.DisplayTitle || (a.IsPlacementPoints &&
        !(a.PlacementPoints ?? new double[0]).SequenceEqual(b.PlacementPoints ?? new double[0]))) return false;
      if (a.Modus == PointOrTime.Points || b.Modus == PointOrTime.Points)
        return a.Modus == b.Modus && a.Minimum == b.Minimum && a.Maximum == b.Maximum
          && a.GenderMode == b.GenderMode && a.TieBreak == b.TieBreak
          && a.Penalty_NumberOfMembersMinDifferentSex == b.Penalty_NumberOfMembersMinDifferentSex
          && a.Penalty_TimeInSeconds == b.Penalty_TimeInSeconds && a.Penalty_Points == b.Penalty_Points;
      return a.Modus == b.Modus && a.Minimum == b.Minimum && a.Maximum == b.Maximum
        && (a.GenderMode == b.GenderMode ||
          (a.GenderMinimum > 0 && b.GenderMinimum > 0 &&
            (a.GenderMode == TeamGenderMode.Any || a.GenderMode == TeamGenderMode.Mixed) &&
            (b.GenderMode == TeamGenderMode.Any || b.GenderMode == TeamGenderMode.Mixed)))
        && a.GenderMinimum == b.GenderMinimum && a.TieBreak == b.TieBreak
        && (a.GenderMinimum == 0 || a.EffectiveQuotaFailure == b.EffectiveQuotaFailure)
        && (a.GenderMinimum == 0 || a.EffectiveQuotaFailure != TeamQuotaFailure.FixedPenalty
          || a.Penalty_TimeInSeconds == b.Penalty_TimeInSeconds)
        && a.Penalty_Points == b.Penalty_Points;
    }
  }


  public class TeamRaceResultViewProvider : ViewProvider
  {
    protected TeamRaceResultConfig _config;
    private readonly int _slot;
    public int Slot => _slot;
    public TeamRaceResultConfig Config => _config.Copy();
    private bool modernPoints => _config.Modus == PointOrTime.RacePoints || _config.IsPlacementPoints;
    private bool runPlacement => _config.Modus == PointOrTime.PlacementPointsPerRun;
    private readonly List<ItemsChangeObservableCollection<RunResult>> _observedRunResults = new List<ItemsChangeObservableCollection<RunResult>>();
    private readonly HashSet<Team> _observedTeams = new HashSet<Team>();

    protected ResultSorter<TeamResultViewItem> _comparer;
    protected ResultSorter<ITeamResultViewResultsItem> _comparerTeamParticipants;
    protected Race _race;
    protected AppDataModel _appDataModel;

    protected ObservableCollection<TeamResultViewItem> _teamResults;
    protected ObservableCollection<ITeamResultViewListItems> _teamViewResults;
    protected ItemsChangeObservableCollection<RaceResultItem> _raceResults;
    private ItemsChangeObservableCollection<RaceParticipant> _raceParticipants;
    private bool _calculating;
    private readonly HashSet<RaceResultItem> _observedResults = new HashSet<RaceResultItem>();
    private readonly Dictionary<string, bool?> _overrides = new Dictionary<string, bool?>();

    private string overrideKey(TeamParticipantItem item)
    {
      return string.IsNullOrEmpty(item.Participant.Id) ? null :
        "TeamSelection_" + _race.RaceType + "_" + (_slot == 1 ? "" : _slot + "_") + item.Participant.Id;
    }

    private bool? readOverride(TeamParticipantItem item)
    {
      var key = overrideKey(item);
      if (key == null) return null;
      if (!_overrides.TryGetValue(key, out var value))
      {
        var stored = _appDataModel.GetDB().GetKeyValue(key);
        value = stored == "1" ? (bool?)true : stored == "0" ? (bool?)false : null;
        _overrides[key] = value;
      }
      return value;
    }

    private void saveOverride(TeamParticipantItem item)
    {
      var key = overrideKey(item);
      if (key == null) return;
      var value = item.ConsiderOverride;
      _appDataModel.GetDB().StoreKeyValue(key, value == true ? "1" : value == false ? "0" : "");
      _overrides[key] = value;
    }

    public TeamRaceResultViewProvider(TeamRaceResultConfig config, int slot = 1)
    {
      _slot = slot;
      _config = config.Copy();
      if (_config.IsTimeMode)
      {
        _comparer = new TeamTimeSorter(_config.TieBreak);
        _comparer.SetGrouping("");
        _comparerTeamParticipants = new TeamParticipantsSorterByTime();
      }
      else
      {
        _comparerTeamParticipants = new TeamParticipantsSorterByPoints();
        _comparer = modernPoints ? (ResultSorter<TeamResultViewItem>)new TeamScoredPointsSorter(_config) : new TeamPointsSorter();
      }
    }

    public override ViewProvider Clone()
    {
      return new TeamRaceResultViewProvider(_config, _slot);
    }

    public virtual void Init(Race race, AppDataModel appDataModel)
    {
      _race = race;
      _appDataModel = appDataModel;
      _overrides.Clear();

      _teamResults = new ObservableCollection<TeamResultViewItem>();
      _teamViewResults = new ObservableCollection<ITeamResultViewListItems>();

      // Watch for changes of race results
      _raceResults = _race.GetResultViewProvider().GetViewList();
      _raceResults.CollectionChanged += OnRaceResults_CollectionChanged;
      // Changing a participant's team does not necessarily change the individual result.
      _raceParticipants = race.GetParticipants();
      _raceParticipants.ItemChanged += OnRaceParticipantChanged;
      _raceParticipants.CollectionChanged += OnRaceRosterChanged;
      _race.PropertyChanged += OnRaceStateChanged;
      _appDataModel.TeamAssignmentsChanged += onAssignmentsChanged;
      if (runPlacement)
      {
        observeRunPlacementResults();
        _race.RunsChanged += OnRunPlacementRunsChanged;
      }
      // Initial update
      OnRaceResults_CollectionChanged(_raceResults, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));

      FinalizeInit();
    }


    // A report snapshot must not modify the live grouping or write selection overrides.
    private RaceRun _snapshotRun;
    private bool raceComplete => _snapshotRun?.IsComplete ?? _race.IsComplete;
    public void InitRunSnapshot(Race race, RaceRun run)
    {
      _race = race;
      _appDataModel = race.GetDataModel();
      _snapshotRun = run;
      _teamResults = new ObservableCollection<TeamResultViewItem>();
      _teamViewResults = new ObservableCollection<ITeamResultViewListItems>();
      _raceResults = new ItemsChangeObservableCollection<RaceResultItem>();
      var raw = run.GetResultList().ToDictionary(r => r.Participant);
      foreach (var member in race.GetParticipants())
      {
        raw.TryGetValue(member, out var result);
        var item = new RaceResultItem(member) { TotalTime = result?.Runtime,
          ResultCode = result?.ResultCode ?? EResultCode.NotSet, DisqualText = result?.DisqualText };
        if (result != null) item.SetRunResult(run.Run, new RunResultWithPosition(result));
        _raceResults.Add(item);
      }
      Calculate();
      FinalizeInit();
    }

    protected override void Uninit()
    {
      unobserveRunPlacementResults();
      if (_race != null) _race.RunsChanged -= OnRunPlacementRunsChanged;
      if (_raceResults != null)
      {
        _raceResults.CollectionChanged -= OnRaceResults_CollectionChanged;
        foreach (var item in _observedResults)
          item.PropertyChanged -= OnRaceResultItem_Changed;
        _observedResults.Clear();
      }

      if (_raceParticipants != null)
      {
        _raceParticipants.ItemChanged -= OnRaceParticipantChanged;
        _raceParticipants.CollectionChanged -= OnRaceRosterChanged;
      }
      if (_race != null) _race.PropertyChanged -= OnRaceStateChanged;

      if (_teamResults != null)
        foreach (var item in _teamResults)
          item.PropertyChanged -= OnTeamResultViewItem_PropertyChanged;

      if (_appDataModel != null) _appDataModel.TeamAssignmentsChanged -= onAssignmentsChanged;
      foreach (var team in _observedTeams) team.PropertyChanged -= OnRaceResultItem_Changed;
      _observedTeams.Clear();
      base.Uninit();
    }


    public string TeamGrouping { get; private set; } = "";
    public override void ChangeGrouping(string propertyName)
    {
      propertyName = propertyName ?? "";
      if (TeamGrouping == propertyName) return;
      TeamGrouping = propertyName;
      var binding = propertyName.Length == 0 ? "" : "StandingGroup";
      if (ActiveGrouping == binding) Calculate();
      else base.ChangeGrouping(binding);
    }

    private TeamStandingGroupKey standingGroup(TeamResultViewItem team, IEnumerable<RaceResultItem> roster)
    {
      if (TeamGrouping == "Team.Group")
        return TeamStandingGroupKey.From(team.Team?.Group);
      object key(RaceParticipant member)
      {
        switch (TeamGrouping)
        {
          case "Participant.Class": return member.Class;
          case "Participant.Group": return member.Group;
          case "Participant.Sex": return member.Sex?.Name;
          case "Participant.Nation": return string.IsNullOrWhiteSpace(member.Nation) ? null : member.Nation.Trim().ToUpperInvariant();
          default: return null;
        }
      }
      var keys = roster.Select(r => key(r.Participant)).Distinct().ToList();
      return keys.Count > 1 ? TeamStandingGroupKey.Mixed : TeamStandingGroupKey.From(keys.FirstOrDefault());
    }

    protected override void OnChangeGrouping(string propertyName)
    {
      _comparer.SetGrouping(propertyName);

      Calculate();
    }


    private void OnRaceResults_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
    {
      // Sorting the race results moves items; the team results do not change by that
      if (e.Action == NotifyCollectionChangedAction.Move)
        return;

      if (e.Action == NotifyCollectionChangedAction.Reset)
      {
        foreach (var item in _observedResults)
          item.PropertyChanged -= OnRaceResultItem_Changed;
        _observedResults.Clear();
        foreach (var item in _raceResults)
          if (_observedResults.Add(item)) item.PropertyChanged += OnRaceResultItem_Changed;
      }
      else
      {
        if (e.OldItems != null)
          foreach (RaceResultItem item in e.OldItems)
            if (_observedResults.Remove(item)) item.PropertyChanged -= OnRaceResultItem_Changed;
        if (e.NewItems != null)
          foreach (RaceResultItem item in e.NewItems)
            if (_observedResults.Add(item)) item.PropertyChanged += OnRaceResultItem_Changed;
      }
      Calculate();
    }


    void Calculate()
    {
      if (_calculating) return;
      _calculating = true;
      try
      {
        calculateCore();
      }
      finally { _calculating = false; }
    }

    private void calculateCore()
    {
      // Pure race points, without list points, applied penalty or individual points provider.
      string racePointsBlock = _config.Modus == PointOrTime.RacePoints
        ? RaceConfigurationValidator.RacePointsUnavailableReason(_race.RaceConfiguration.ValueF) : null;
      var racePoints = new Dictionary<RaceResultItem, double>();
      if (_config.Modus == PointOrTime.RacePoints && racePointsBlock == null)
      {
        var valid = _raceResults.Where(r => r.ResultCode == EResultCode.Normal && r.Runtime.HasValue
          && r.Runtime.Value > TimeSpan.Zero).Select(r => new { Result = r, Key = referenceKey(r.Participant) }).Where(r => r.Key != null);
        foreach (var scope in valid.GroupBy(r => r.Key))
        {
          double best = scope.Min(r => r.Result.Runtime.Value.TotalSeconds);
          foreach (var r in scope.Select(item => item.Result))
            racePoints[r] = Math.Round(_race.RaceConfiguration.ValueF * (r.Runtime.Value.TotalSeconds / best - 1.0), 2);
        }
      }
      // Group By Team
      var itemsPerTeam = _raceResults.GroupBy(i => _appDataModel.GetTeamAssignment(i.Participant.Participant, _slot))
        .Where(g => g.Key != null).ToList();
      var placement = new Dictionary<RaceResultItem, double>();
      var deficits = new Dictionary<RaceResultItem, TimeSpan>();
      if (_config.Modus == PointOrTime.PlacementPoints || _config.Modus == PointOrTime.Deficit)
      {
        // Reference all valid individual results, including competitors without a team.
        // Missing classification is not a distinct one-person scoring category.
        var valid = _raceResults.Where(r => r.ResultCode == EResultCode.Normal && r.Runtime.HasValue)
          .Select(r => new { Result = r, Key = referenceKey(r.Participant) }).Where(r => r.Key != null);
        foreach (var scope in valid.GroupBy(r => r.Key))
        {
          int position = 1;
          var best = scope.Min(r => r.Result.Runtime.Value);
          foreach (var g in scope.GroupBy(r => r.Result.Runtime.Value).OrderBy(g => g.Key))
          {
            foreach (var runner in g)
            {
              placement[runner.Result] = _config.PointsForPosition(position);
              deficits[runner.Result] = g.Key - best;
            }
            position += g.Count();
          }
        }
      }

      // Rank each started run independently, including participants without a team.
      // Read the original run results rather than the combined individual result: a
      // later DNF/DSQ or a best-of-runs combination must not erase valid earlier points.
      var runScores = new Dictionary<uint, Dictionary<RaceParticipant, double>>();
      var runResults = new Dictionary<uint, Dictionary<RaceParticipant, RunResult>>();
      if (runPlacement)
      {
        var roster = new HashSet<RaceParticipant>(_raceResults.Select(r => r.Participant));
        foreach (var run in _race.GetRuns())
        {
          var results = run.GetResultList().Where(r => roster.Contains(r.Participant)).ToDictionary(r => r.Participant);
          runResults[run.Run] = results;
          if (!results.Values.Any(r => (r.ResultCode == EResultCode.Normal && r.Runtime.HasValue)
            || (r.ResultCode != EResultCode.Normal && r.ResultCode != EResultCode.NotSet))) continue;
          var scores = new Dictionary<RaceParticipant, double>();
          runScores[run.Run] = scores;
          var valid = results.Values.Where(r => r.ResultCode == EResultCode.Normal && r.Runtime.HasValue && r.Runtime.Value > TimeSpan.Zero)
            .Select(r => new { Result = r, Key = referenceKey(r.Participant) }).Where(r => r.Key != null);
          foreach (var scope in valid.GroupBy(r => r.Key))
          {
            int position = 1;
            foreach (var equalTime in scope.GroupBy(r => r.Result.Runtime.Value).OrderBy(g => g.Key))
            {
              foreach (var runner in equalTime) scores[runner.Result.Participant] = _config.PointsForPosition(position);
              position += equalTime.Count();
            }
          }
        }
      }

      // A team may have lost its last member after reassignment or participant removal.
      var activeTeams = new HashSet<Team>(itemsPerTeam.Select(g => g.Key));
      foreach (var removed in _observedTeams.Where(t => !activeTeams.Contains(t)).ToList())
      { removed.PropertyChanged -= OnRaceResultItem_Changed; _observedTeams.Remove(removed); }
      foreach (var active in activeTeams)
        if (_observedTeams.Add(active)) active.PropertyChanged += OnRaceResultItem_Changed;
      foreach (var obsolete in _teamResults.Where(t => !activeTeams.Contains(t.Team)).ToList())
      {
        obsolete.PropertyChanged -= OnTeamResultViewItem_PropertyChanged;
        _teamResults.Remove(obsolete);
      }

      foreach (var team in itemsPerTeam)
      {
        var trri = _teamResults.FirstOrDefault(t => t.Team == team.Key);
        if (trri == null)
        {
          trri = new TeamResultViewItem(team.Key);
          trri.PropertyChanged += OnTeamResultViewItem_PropertyChanged;
          _teamResults.Add(trri);
        }

        // Update RaceResults and Calculate time and points
        trri.SetRaceResults(team.ToList(), _comparerTeamParticipants);

        trri.RemovePenalty();
        if (runPlacement)
          calculateRunPlacement(trri, runScores, runResults);
        else if (_config.IsTimeMode || modernPoints)
        {
          var members = trri.RaceResults.OfType<TeamParticipantItem>().ToList();
          foreach (var member in members)
          {
            member.AssignedPoints = _config.Modus == PointOrTime.PlacementPoints
              ? (placement.TryGetValue(member.Original, out double pts) ? pts : -1)
              : _config.Modus == PointOrTime.RacePoints ? (racePoints.TryGetValue(member.Original, out double rp) ? rp : -1) : (double?)null;
            member.IsDeficitMode = _config.Modus == PointOrTime.Deficit;
            member.AssignedDeficit = _config.Modus == PointOrTime.Deficit && deficits.TryGetValue(member.Original, out TimeSpan deficit)
              ? (TimeSpan?)deficit : null;
            member.ConsiderOverride = readOverride(member);
            member.Eligible = member.ResultCode == EResultCode.Normal && member.Runtime.HasValue
              && (!modernPoints || (member.Points >= 0 && !double.IsInfinity(member.Points)))
              && (_config.Modus != PointOrTime.Deficit || member.AssignedDeficit.HasValue)
              && racePointsBlock == null
              && (_config.GenderMode != TeamGenderMode.Women || member.IsWoman)
              && (_config.GenderMode != TeamGenderMode.Men || member.IsMan);
          }
          if (_config.Modus == PointOrTime.Deficit)
          {
            members = members.OrderByDescending(r => r.Eligible).ThenBy(r => r.ScoringTime ?? TimeSpan.MaxValue)
              .ThenBy(r => r.Runtime).ThenBy(r => r.Participant.StartNumber).ToList();
            trri.RaceResults.Clear();
            trri.RaceResults.AddRange(members);
          }
          if (modernPoints)
          {
            members = members.OrderByDescending(r => r.Eligible)
              .ThenBy(r => _config.HigherPointsWin ? -r.Points : r.Points)
              .ThenBy(r => r.Runtime).ThenBy(r => r.Participant.StartNumber).ToList();
            trri.RaceResults.Clear();
            trri.RaceResults.AddRange(members);
          }
          selectTimeParticipants(members);
          var selected = members.Where(r => r.Consider).ToList();
          trri.ScoredMemberCount = selected.Count;
          trri.PenaltyTime = TimeSpan.Zero;
          trri.RawPoints = trri.PenaltyPoints = 0;
          int women = selected.Count(r => r.IsWoman), men = selected.Count(r => r.IsMan);
          bool quotaMissing = _config.GenderMinimum > 0 &&
            (women < _config.GenderMinimum || men < _config.GenderMinimum);
          var failure = _config.EffectiveQuotaFailure;
          string reason = racePointsBlock ?? (selected.Count < _config.Minimum
            ? $"Nur {selected.Count} von {_config.Minimum} erforderlichen Läufern mit " + (modernPoints ? "gültigem Punkteergebnis" : _config.Modus == PointOrTime.Deficit ? "gültigem Rückstand / Bezugswertung" : "gültiger Zeit") +
              (members.Count(r => r.Eligible) > selected.Count ? " ausgewählt" : "")
            : selected.Count > _config.Maximum
              ? $"Zu viele ausgewählte Teilnehmer ({selected.Count}/{_config.Maximum})" : null);
          if (reason == null && quotaMissing)
          {
            if (failure == TeamQuotaFailure.NoRanking)
              reason = $"Geschlechterquote nicht erfüllt (W: {women}, M: {men}, je mindestens {_config.GenderMinimum})";
            else if (failure == TeamQuotaFailure.FixedPenalty && !(modernPoints ? _config.ValidPenaltyPoints : _config.ValidPenaltyTime))
              reason = modernPoints ? "Ungültige Mannschafts-Strafpunkte" : "Ungültige Mannschafts-Strafzeit";
          }
          bool ranked = reason == null;
          foreach (var member in members) member.TeamIsRanked = ranked;
          if (!ranked)
          {
            trri.TotalTime = null;
            trri.Points = -1;
            // A team outside the ranking is not itself disqualified.
            bool waitingForResults = selected.Count < _config.Minimum ||
              (selected.Count <= _config.Maximum && quotaMissing && failure == TeamQuotaFailure.NoRanking);
            bool provisional = !raceComplete && waitingForResults;
            trri.ResultCode = provisional ? EResultCode.NotSet : EResultCode.NQ;
            trri.StandingStatus = provisional ? "Vorläufig – noch nicht gewertet" : "Nicht gewertet";
            trri.DisqualText = reason;
          }
          else
          {
            if (modernPoints)
            {
              trri.TotalTime = null;
              trri.RawPoints = selected.Sum(r => r.Points);
              trri.PenaltyPoints = quotaMissing && failure == TeamQuotaFailure.FixedPenalty ? _config.Penalty_Points : 0;
              trri.Points = Math.Round(_config.HigherPointsWin ? Math.Max(0, trri.RawPoints - trri.PenaltyPoints)
                : trri.RawPoints + trri.PenaltyPoints, 2);
            }
            else
            {
              if (quotaMissing && failure == TeamQuotaFailure.FixedPenalty)
              {
                trri.PenaltyTime = TimeSpan.FromSeconds(_config.Penalty_TimeInSeconds);
                trri.AddPenalty(new TeamResultPenaltyItem(trri.PenaltyTime, team.Key));
              }
              trri.TotalTime = TimeSpan.FromTicks(selected.Sum(r => r.ScoringTime.Value.Ticks)) + trri.PenaltyTime;
            }
            trri.ResultCode = EResultCode.Normal;
            trri.StandingStatus = "Gewertet";
            trri.DisqualText = "";
          }
        }
        else
        {
          // Existing experimental points calculation stays unchanged.
          autoSelectParticipants(trri.RaceResults);
          var consideredTeamMembers = trri.RaceResults.Where(r => r.Consider);
          if (!checkSexConstraint(consideredTeamMembers))
            trri.AddPenalty(new TeamResultPenaltyItem(TimeSpan.FromSeconds(_config.Penalty_TimeInSeconds), team.Key));
          trri.Points = consideredTeamMembers.Sum(r => r.Points);
        }
        trri.StandingGroup = standingGroup(trri, team);
        foreach (var member in trri.RaceResults.OfType<TeamParticipantItem>()) member.StandingGroup = trri.StandingGroup;
        foreach (var penalty in trri.RaceResults.OfType<TeamResultPenaltyItem>()) penalty.StandingGroup = trri.StandingGroup;
      }

      // Group, Sort and Rank the teams
      _teamResults.Sort(_comparer);
      if (_config.IsTimeMode)
        updateTimePositions();
      else if (modernPoints)
        updateModernPointsPositions();
      else
        updatePositionsByPoints();

      // Build viewable List (Flatten)
      _teamViewResults.Clear();
      foreach (var team in _teamResults)
      {
        _teamViewResults.Add(team);
        foreach (var participants in team.RaceResults)
        {
          _teamViewResults.Add(participants);
        }
      }
    }

    private void observeRunPlacementResults()
    {
      foreach (var run in _race.GetRuns())
      {
        var results = run.GetResultList();
        results.CollectionChanged += OnRunPlacementCollectionChanged;
        results.ItemChanged += OnRunPlacementItemChanged;
        _observedRunResults.Add(results);
      }
    }

    private void unobserveRunPlacementResults()
    {
      foreach (var results in _observedRunResults)
      {
        results.CollectionChanged -= OnRunPlacementCollectionChanged;
        results.ItemChanged -= OnRunPlacementItemChanged;
      }
      _observedRunResults.Clear();
    }

    private void OnRunPlacementRunsChanged(object sender, EventArgs e)
    {
      unobserveRunPlacementResults();
      observeRunPlacementResults();
      Calculate();
    }
    private void OnRunPlacementCollectionChanged(object sender, NotifyCollectionChangedEventArgs e) => Calculate();
    private void OnRunPlacementItemChanged(object sender, PropertyChangedEventArgs e)
    {
      if (e == null || e.PropertyName == nameof(RunResult.Runtime) || e.PropertyName == nameof(RunResult.ResultCode) || e.PropertyName == nameof(RunResult.DisqualText))
        Calculate();
    }

    private void calculateRunPlacement(TeamResultViewItem team,
      Dictionary<uint, Dictionary<RaceParticipant, double>> scores,
      Dictionary<uint, Dictionary<RaceParticipant, RunResult>> results)
    {
      var members = team.RaceResults.OfType<TeamParticipantItem>().ToList();
      var selectedByRun = new Dictionary<uint, List<TeamParticipantItem>>();
      var selectedUnion = new HashSet<TeamParticipantItem>();
      bool switching = _config.RunSelection == TeamRunSelection.PerRun;
      foreach (var member in members)
      {
        member.IsRunPlacement = true;
        member.RunPointCells = Enumerable.Repeat("–", _race.GetMaxRun() + 1).ToArray();
        member.AssignedPoints = scores.Values.Where(s => s.ContainsKey(member.Participant)).Sum(s => s[member.Participant]);
        member.ConsiderOverride = readOverride(member);
        member.Eligible = scores.Values.Any(s => s.ContainsKey(member.Participant))
          && (_config.GenderMode != TeamGenderMode.Women || member.IsWoman)
          && (_config.GenderMode != TeamGenderMode.Men || member.IsMan);
        if (!scores.Values.Any(s => s.ContainsKey(member.Participant))) member.AssignedPoints = -1;
      }
      // In fixed mode, select once from the sum of all individual run points.
      var ordered = members.OrderByDescending(m => m.Points).ThenBy(m => m.Participant.StartNumber).ToList();
      var fixedMembers = switching ? new List<TeamParticipantItem>() : chooseParticipants(ordered.Where(m => m.Eligible).ToList());
      if (!switching) selectedUnion.UnionWith(fixedMembers);
      foreach (var run in scores.OrderBy(r => r.Key))
      {
        var eligible = members.Where(m => m.Eligible && run.Value.ContainsKey(m.Participant))
          .OrderByDescending(m => run.Value[m.Participant])
          .ThenBy(m => results[run.Key][m.Participant].Runtime).ThenBy(m => m.Participant.StartNumber).ToList();
        var chosen = switching ? chooseParticipants(eligible) : fixedMembers.Where(m => run.Value.ContainsKey(m.Participant)).ToList();
        selectedByRun[run.Key] = chosen;
        selectedUnion.UnionWith(chosen);
      }
      team.RunPointCells = Enumerable.Repeat("–", _race.GetMaxRun() + 1).ToArray();
      team.RawPoints = 0;
      foreach (var run in selectedByRun)
      {
        double runPoints = run.Value.Sum(m => scores[run.Key][m.Participant]);
        team.RunPointCells[(int)run.Key] = runPoints.ToString("0.00");
        team.RawPoints += runPoints;
      }
      // Count scoring slots per run when members may change, rather than distinct people.
      team.ScoredMemberCount = switching ? selectedByRun.Values.Sum(s => s.Count) : fixedMembers.Count;
      string reason = scores.Count == 0 ? "Noch keine gültigen Laufpunkte" : null;
      bool quotaMissing = false;
      var selections = switching ? selectedByRun.OrderBy(r => r.Key).ToList()
        : new List<KeyValuePair<uint, List<TeamParticipantItem>>> { new KeyValuePair<uint, List<TeamParticipantItem>>(0, fixedMembers) };
      foreach (var selection in selections)
      {
        var chosen = selection.Value;
        string prefix = switching ? $"Lauf {selection.Key}: " : "";
        if (reason == null && chosen.Count < _config.Minimum)
          reason = prefix + $"Nur {chosen.Count} von {_config.Minimum} erforderlichen Läufern mit gültigem Punkteergebnis ausgewählt";
        if (reason == null && chosen.Count > _config.Maximum)
          reason = prefix + $"Zu viele ausgewählte Teilnehmer ({chosen.Count}/{_config.Maximum})";
        int women = chosen.Count(m => m.IsWoman), men = chosen.Count(m => m.IsMan);
        bool missing = _config.GenderMinimum > 0 && (women < _config.GenderMinimum || men < _config.GenderMinimum);
        quotaMissing |= missing;
        if (reason == null && missing && _config.EffectiveQuotaFailure == TeamQuotaFailure.NoRanking)
          reason = prefix + $"Geschlechterquote nicht erfüllt (W: {women}, M: {men}, je mindestens {_config.GenderMinimum})";
      }
      if (reason == null && quotaMissing && _config.EffectiveQuotaFailure == TeamQuotaFailure.FixedPenalty && !_config.ValidPenaltyPoints)
        reason = "Ungültige Mannschafts-Strafpunkte";
      // The configured penalty is once per team, even when quotas fail in several runs.
      team.PenaltyPoints = quotaMissing && _config.EffectiveQuotaFailure == TeamQuotaFailure.FixedPenalty && _config.ValidPenaltyPoints
        ? _config.Penalty_Points : 0;
      team.TotalTime = null;
      team.PenaltyTime = TimeSpan.Zero;
      bool ranked = reason == null;
      team.Points = ranked ? Math.Round(Math.Max(0, team.RawPoints - team.PenaltyPoints), 2) : -1;
      team.ResultCode = ranked ? EResultCode.Normal : !raceComplete ? EResultCode.NotSet : EResultCode.NQ;
      team.StandingStatus = ranked ? "Gewertet" : !raceComplete ? "Vorläufig – noch nicht gewertet" : "Nicht gewertet";
      team.DisqualText = reason ?? "";
      foreach (var member in members)
      {
        int validCount = 0, selectedCount = 0;
        double contribution = 0;
        foreach (var run in results)
        {
          int index = (int)run.Key;
          if (scores.TryGetValue(run.Key, out var runPoints) && runPoints.TryGetValue(member.Participant, out double points))
          {
            validCount++;
            bool counts = selectedByRun[run.Key].Contains(member);
            if (counts) { selectedCount++; contribution += points; }
            member.RunPointCells[index] = counts ? points.ToString("0.00") : "(" + points.ToString("0.00") + ")";
          }
          else if (run.Value.TryGetValue(member.Participant, out var result) && result.ResultCode != EResultCode.Normal && result.ResultCode != EResultCode.NotSet)
            member.RunPointCells[index] = result.ResultCode.Format();
        }
        if (selectedUnion.Contains(member)) member.AssignedPoints = contribution;
        member.PartiallySelected = selectedCount > 0 && selectedCount < validCount;
        member.ConsiderBase = selectedUnion.Contains(member);
        member.TeamIsRanked = ranked;
      }
      team.RaceResults.Clear();
      team.RaceResults.AddRange(members.OrderByDescending(m => m.Consider).ThenByDescending(m => m.Points).ThenBy(m => m.Participant.StartNumber));
    }

    private object referenceKey(RaceParticipant participant)
    {
      switch (_config.ReferenceScope)
      {
        case TeamReferenceScope.Class: return participant.Class;
        case TeamReferenceScope.Group: return participant.Group;
        case TeamReferenceScope.TeamGroup:
          var team = _appDataModel.GetTeamAssignment(participant.Participant, _slot);
          return team == null ? null : (object)team.Group ?? TeamStandingGroupKey.From(null);
        case TeamReferenceScope.Category: return participant.Sex == null || participant.Sex.Name == char.MinValue
          ? null : (object)participant.Sex.Name;
        default: return TeamReferenceScope.Overall;
      }
    }

    private void onAssignmentsChanged(object sender, EventArgs e) => Calculate();

    private void updateModernPointsPositions()
    {
      object group = null;
      uint index = 0, rank = 0;
      TeamResultViewItem previous = null;
      foreach (var item in _teamResults)
      {
        var next = PropertyUtilities.GetPropertyValue(item, _activeGrouping);
        if (!Equals(group, next)) { group = next; index = rank = 0; previous = null; }
        item.DiffToFirst = null;
        item.DiffToFirstPercentage = 0;
        if (item.ResultCode != EResultCode.Normal) { item.Position = 0; continue; }
        index++;
        if (previous == null || TeamScoredPointsSorter.CompareScore(previous, item, _config) != 0) rank = index;
        item.Position = rank;
        previous = item;
      }
    }

    private void selectTimeParticipants(List<TeamParticipantItem> members)
    {
      var chosen = chooseParticipants(members.Where(r => r.Eligible).ToList());
      foreach (var member in members)
        member.ConsiderBase = chosen.Contains(member);
    }

    private List<TeamParticipantItem> chooseParticipants(List<TeamParticipantItem> eligible)
    {
      var chosen = eligible.Where(r => r.ConsiderOverride == true).ToList();
      var available = eligible.Where(r => r.ConsiderOverride == null).ToList();
      // Reserve slots for both gender minima before filling remaining slots by time.
      while (chosen.Count < _config.Maximum)
      {
        bool needWomen = chosen.Count(r => r.IsWoman) < _config.GenderMinimum;
        bool needMen = chosen.Count(r => r.IsMan) < _config.GenderMinimum;
        int missing = Math.Max(0, _config.GenderMinimum - chosen.Count(r => r.IsWoman))
          + Math.Max(0, _config.GenderMinimum - chosen.Count(r => r.IsMan));
        bool canMeetQuota = chosen.Count + missing <= _config.Maximum
          && chosen.Count(r => r.IsWoman) + available.Count(r => r.IsWoman) >= _config.GenderMinimum
          && chosen.Count(r => r.IsMan) + available.Count(r => r.IsMan) >= _config.GenderMinimum;
        var next = canMeetQuota && (needWomen || needMen)
          ? available.FirstOrDefault(r => needWomen && r.IsWoman || needMen && r.IsMan)
          : available.FirstOrDefault();
        if (next == null) break;
        chosen.Add(next);
        available.Remove(next);
      }
      return chosen;
    }

    private void updateTimePositions()
    {
      uint index = 0, rank = 0;
      object group = null;
      TeamResultViewItem previous = null;
      TimeSpan? first = null;
      int firstCount = -1;
      foreach (var team in _teamResults)
      {
        var nextGroup = PropertyUtilities.GetPropertyValue(team, _activeGrouping);
        if (!Equals(group, nextGroup))
        {
          group = nextGroup;
          index = rank = 0;
          previous = null;
          first = null;
          firstCount = -1;
        }
        team.DiffToFirst = null;
        team.DiffToFirstPercentage = 0;
        team.HasDefinedPercentage = false;
        if (!team.TotalTime.HasValue) { team.Position = 0; continue; }
        index++;
        if (previous == null || TeamTimeSorter.CompareScore(previous, team, _config.TieBreak) != 0)
          rank = index;
        team.Position = rank;
        if (firstCount != team.ScoredMemberCount)
        {
          first = team.TotalTime;
          firstCount = team.ScoredMemberCount;
        }
        else
        {
          team.DiffToFirst = team.TotalTime - first;
          if (first.Value.Ticks > 0)
          {
            team.DiffToFirstPercentage = 100.0 * team.DiffToFirst.Value.Ticks / first.Value.Ticks;
            team.HasDefinedPercentage = true;
          }
        }
        previous = team;
      }
    }

    /// <summary>
    /// Sets the positions of the (already sorted) teams based on their points; same points => same position
    /// </summary>
    protected void updatePositionsByPoints()
    {
      uint curPosition = 0;
      uint samePosition = 1;
      object curGroup = null;
      double? lastPoints = null;
      foreach (var item in _teamResults)
      {
        // New group
        if (!Equals(PropertyUtilities.GetPropertyValue(item, _activeGrouping), curGroup))
        {
          curGroup = PropertyUtilities.GetPropertyValue(item, _activeGrouping);
          curPosition = 0;
          samePosition = 1;
          lastPoints = null;
        }

        if (item.Points == lastPoints)
          samePosition++;
        else
        {
          curPosition += samePosition;
          samePosition = 1;
        }

        item.Position = curPosition;
        lastPoints = item.Points;
      }
    }

    protected virtual void autoSelectParticipants(IEnumerable<ITeamResultViewResultsItem> teamMembers)
    {
      var nSelected = 0;
      var raceResults = new List<ITeamResultViewResultsItem>(teamMembers);
      // Overrides get priority regardless of other constraints
      // => consider and remove from raceResults for further processing
      for (var i = raceResults.Count - 1; i >= 0; i--)
      {
        if (raceResults[i] is TeamParticipantItem rr)
        {
          if (rr.ConsiderOverride == true)
          {
            raceResults.RemoveAt(i);
            nSelected++;
          }
          if (rr.ConsiderOverride == false)
          {
            raceResults.RemoveAt(i);
          }
        }
      }
      // Add remaining according to policy
      foreach (TeamParticipantItem rr in raceResults)
      {
        if (nSelected < _config.NumberOfMembersMax)
        {
          rr.ConsiderBase = true;
          nSelected++;
        }
        else
        {
          rr.ConsiderBase = false;
        }
      }
    }

    protected bool checkSexConstraint(IEnumerable<ITeamResultViewResultsItem> teamMembers)
    {
      // Check sex constraint
      var sexCounts = new Dictionary<ParticipantCategory, int>();
      foreach (var r in teamMembers)
      {
        if (r is TeamParticipantItem rr)
        {
          var sex = rr.Participant.Sex;
          if (sex != null)
          {
            if (sex != null && !sexCounts.ContainsKey(sex))
              sexCounts.Add(sex, 0);
            if (rr.Consider)
              sexCounts[rr.Participant.Sex]++;
          }
        }
      }

      if (_config.Penalty_NumberOfMembersMinDifferentSex > 0 && sexCounts.Count < 2)
        return false;
      foreach (var s in sexCounts)
      {
        if (s.Value < _config.Penalty_NumberOfMembersMinDifferentSex)
          return false;
      }
      return true;
    }

    private void OnTeamResultViewItem_PropertyChanged(object sender, PropertyChangedEventArgs e)
    {
      if (_calculating) return;
      if (_snapshotRun == null && (_config.IsTimeMode || modernPoints) && e is TeamSelectionChangedEventArgs selection)
        saveOverride(selection.Item);
      if (e.PropertyName == "RaceResults")
        Calculate();
    }

    private void OnRaceStateChanged(object sender, PropertyChangedEventArgs e)
    {
      if (e.PropertyName == nameof(Race.IsComplete)) Calculate();
    }

    private void OnRaceRosterChanged(object sender, NotifyCollectionChangedEventArgs e) => Calculate();

    private void OnRaceParticipantChanged(object sender, PropertyChangedEventArgs e)
    {
      if (e == null || e.PropertyName == nameof(RaceParticipant.Team) || e.PropertyName == nameof(RaceParticipant.TeamGroup) || e.PropertyName == nameof(RaceParticipant.Nation) || e.PropertyName == nameof(RaceParticipant.Sex) || e.PropertyName == nameof(RaceParticipant.Points) || e.PropertyName == nameof(RaceParticipant.Class) || e.PropertyName == nameof(RaceParticipant.Group))
        Calculate();
    }

    private void OnRaceResultItem_Changed(object sender, PropertyChangedEventArgs e)
    {
      // Teams are based on time, points and result of their members, not on positions (neither in the race nor in the runs)
      if (ViewProviderHelpers.IsPositionProperty(e) || e?.PropertyName == nameof(RaceResultItem.SubResults))
        return;

      Calculate();
    }

    protected override object GetViewSource()
    {
      return _teamViewResults;
    }
  }


  public class TeamTimeSorter : ResultSorter<TeamResultViewItem>
  {
    private readonly TeamTieBreak _tieBreak;
    public TeamTimeSorter(TeamTieBreak tieBreak = TeamTieBreak.SharedRank) { _tieBreak = tieBreak; }

    private static TimeSpan best(TeamResultViewItem team, Func<TeamParticipantItem, bool> predicate)
    {
      return team.RaceResults.OfType<TeamParticipantItem>()
        .Where(r => r.Consider && r.ScoringTime.HasValue && predicate(r))
        .Select(r => r.ScoringTime.Value).DefaultIfEmpty(TimeSpan.MaxValue).Min();
    }

    public static int CompareScore(TeamResultViewItem x, TeamResultViewItem y, TeamTieBreak tieBreak)
    {
      if (!x.TotalTime.HasValue) return y.TotalTime.HasValue ? 1 : 0;
      if (!y.TotalTime.HasValue) return -1;
      // Do not reward a team for summing fewer runners.
      int score = y.ScoredMemberCount.CompareTo(x.ScoredMemberCount);
      if (score != 0) return score;
      score = x.TotalTime.Value.CompareTo(y.TotalTime.Value);
      if (score != 0) return score;
      if (tieBreak == TeamTieBreak.BestIndividual)
        return best(x, r => true).CompareTo(best(y, r => true));
      if (tieBreak == TeamTieBreak.BestWomanThenMan)
      {
        score = best(x, r => r.IsWoman).CompareTo(best(y, r => r.IsWoman));
        return score != 0 ? score : best(x, r => r.IsMan).CompareTo(best(y, r => r.IsMan));
      }
      return 0;
    }

    public override int Compare(TeamResultViewItem x, TeamResultViewItem y)
    {
      int score = CompareGroup(x, y);
      if (score != 0) return score;
      score = CompareScore(x, y, _tieBreak);
      return score != 0 ? score : string.Compare(x.Name, y.Name, global::System.StringComparison.CurrentCulture);
    }
  }
  public class TeamScoredPointsSorter : ResultSorter<TeamResultViewItem>
  {
    private readonly TeamRaceResultConfig _config;
    public TeamScoredPointsSorter(TeamRaceResultConfig config) { _config = config; }
    private static double best(TeamResultViewItem team, Func<TeamParticipantItem, bool> predicate, bool higher)
      => team.RaceResults.OfType<TeamParticipantItem>().Where(r => r.Consider && predicate(r))
        .Select(r => higher ? -r.Points : r.Points).DefaultIfEmpty(double.PositiveInfinity).Min();
    public static int CompareScore(TeamResultViewItem x, TeamResultViewItem y, TeamRaceResultConfig c)
    {
      if (x.ResultCode != EResultCode.Normal) return y.ResultCode == EResultCode.Normal ? 1 : 0;
      if (y.ResultCode != EResultCode.Normal) return -1;
      int score = y.ScoredMemberCount.CompareTo(x.ScoredMemberCount);
      if (score != 0) return score;
      score = c.HigherPointsWin ? y.Points.CompareTo(x.Points) : x.Points.CompareTo(y.Points);
      if (score != 0) return score;
      if (c.TieBreak == TeamTieBreak.BestIndividual) return best(x, r => true, c.HigherPointsWin).CompareTo(best(y, r => true, c.HigherPointsWin));
      if (c.TieBreak == TeamTieBreak.BestWomanThenMan)
      {
        score = best(x, r => r.IsWoman, c.HigherPointsWin).CompareTo(best(y, r => r.IsWoman, c.HigherPointsWin));
        return score != 0 ? score : best(x, r => r.IsMan, c.HigherPointsWin).CompareTo(best(y, r => r.IsMan, c.HigherPointsWin));
      }
      return 0;
    }
    public override int Compare(TeamResultViewItem x, TeamResultViewItem y)
    {
      int score = CompareGroup(x, y);
      if (score != 0) return score;
      score = CompareScore(x, y, _config);
      return score != 0 ? score : string.Compare(x.Name, y.Name, global::System.StringComparison.CurrentCulture);
    }
  }

  public class TeamPointsSorter : ResultSorter<TeamResultViewItem>
  {
    public override int Compare(TeamResultViewItem teamX, TeamResultViewItem teamY)
    {
      int groupCompare = CompareGroup(teamX, teamY);
      if (groupCompare != 0)
        return groupCompare;

      // If equal, consider startnumber as well
      var pointsComp = teamX.Points < teamY.Points ? 1 : teamX.Points == teamY.Points ? 0 : -1;
      if (pointsComp == 0)
        return teamX.Name.CompareTo(teamY.Name);

      return pointsComp;
    }
  }


  public abstract class BaseTeamResultViewResultsItemSorter : ResultSorter<ITeamResultViewResultsItem>
  {
    bool _startNumberAscending = true;
    protected int compareStartNumber(ITeamResultViewResultsItem pX, ITeamResultViewResultsItem pY)
    {
      if (pX.Original?.Participant == null && pY.Original?.Participant == null)
        return 0;
      if (pX.Original?.Participant == null)
        return -1;
      if (pY.Original?.Participant == null)
        return 1;

      return (_startNumberAscending ? 1 : -1) * pX.Original.Participant.StartNumber.CompareTo(pY.Original?.Participant.StartNumber);
    }
  }


  public class TeamParticipantsSorterByTime : BaseTeamResultViewResultsItemSorter
  {
    public override int Compare(ITeamResultViewResultsItem pX, ITeamResultViewResultsItem pY)
    {
      TimeSpan? tX = null, tY = null;

      if (pX.ResultCode == RunResult.EResultCode.Normal)
        tX = pX.Runtime;

      if (pY.ResultCode == RunResult.EResultCode.Normal)
        tY = pY.Runtime;

      // Sort by time
      if (tX != null && tY == null)
        return -1;

      if (tX == null && tY != null)
        return 1;

      // If no time, use startnumber
      if (tX == null && tY == null)
        return compareStartNumber(pX, pY);

      // Main comparison: based on time
      int timeComp = TimeSpan.Compare((TimeSpan)tX, (TimeSpan)tY);
      // If equal, consider startnumber as well
      if (timeComp == 0)
        return compareStartNumber(pX, pY);
      return timeComp;
    }

  }

  public class TeamParticipantsSorterByPoints : BaseTeamResultViewResultsItemSorter
  {
    bool _startNumberAscending = true;
    public override int Compare(ITeamResultViewResultsItem pX, ITeamResultViewResultsItem pY)
    {
      var pointsComp = pX.Points < pY.Points ? 1 : pX.Points == pY.Points ? 0 : -1;
      // If equal, consider startnumber as well
      if (pointsComp == 0)
        return compareStartNumber(pX, pY);
      return pointsComp;
    }
  }



  /// <summary>
  /// Interface of common properties for entries in the team reuslt data grid
  /// </summary>
  public interface ITeamResultViewListItems : INotifyPropertyChanged, IHasPositions
  {
    string Name { get; }
    string Fullname { get; }
    double Points { get; }
  }

  public interface ITeamResultViewResultsItem : ITeamResultViewListItems
  {
    RaceResultItem Original { get; }
    bool Consider { get; }
  }


  /// <summary>
  /// Represents a team participant result, possibility to enable/disable whether the item shall be included in the team results
  /// </summary>
  // Group objects maintain identity (two groups may have the same visible label)
  // and a deterministic order. Synthetic groups are separate from real groups.
  public sealed class TeamStandingGroupKey : IComparable
  {
    private readonly object _value;
    private readonly int _kind;
    private TeamStandingGroupKey(object value, int kind) { _value = value; _kind = kind; }
    public static TeamStandingGroupKey From(object value) => new TeamStandingGroupKey(value, value == null ? 2 : 0);
    public static TeamStandingGroupKey Mixed => new TeamStandingGroupKey(null, 1);
    public override string ToString() => _kind == 1 ? "Gemischt" : _kind == 2 ? "Ohne Angabe" : _value.ToString();
    public override bool Equals(object obj) => obj is TeamStandingGroupKey other && _kind == other._kind && object.Equals(_value, other._value);
    public override int GetHashCode() => (_value?.GetHashCode() ?? 0) ^ _kind;
    public int CompareTo(object obj)
    {
      if (!(obj is TeamStandingGroupKey other)) return 1;
      int kind = _kind.CompareTo(other._kind);
      if (kind != 0) return kind;
      if (Equals(other)) return 0;
      int cmp = _value is IComparable comparable && _value.GetType() == other._value?.GetType()
        ? comparable.CompareTo(other._value) : string.Compare(ToString(), other.ToString(), global::System.StringComparison.CurrentCulture);
      if (cmp != 0) return cmp;
      if (_value is HasSortableName a && other._value is HasSortableName b)
      {
        cmp = string.CompareOrdinal(a.Id, b.Id);
        if (cmp != 0) return cmp;
      }
      return GetHashCode().CompareTo(other.GetHashCode());
    }
  }

  public class TeamParticipantItem : ITeamResultViewResultsItem
  {
    public TeamStandingGroupKey StandingGroup { get; internal set; }
    public class AutoManualCheckValue
    {
      bool _base;
      bool? _override;

      public bool Value
      {
        get
        {
          if (_override != null)
            return (bool)_override;
          return _base;
        }
        set
        {
          if (_override != null)
          {
            if (_base == value)
              _override = null;
            else
              _override = value;
          }
          else
          {
            _override = value;
          }
        }
      }
      public bool BaseValue
      {
        get { return _base; }
        set { _base = value; }
      }
      public bool? OverrideValue
      {
        get { return _override; }
        set { _override = value; }
      }
    }


    readonly RaceResultItem _rri;
    AutoManualCheckValue _consider;

    private readonly Team _assignedTeam;
    public TeamParticipantItem(RaceResultItem rri, Team assignedTeam = null)
    {
      _assignedTeam = assignedTeam;
      _rri = rri;
      _consider = new AutoManualCheckValue();
    }

    public string Name { get { return _rri.Participant.Name; } }
    public string Fullname { get { return _rri.Participant.Fullname; } }
    public Team Team { get { return _assignedTeam ?? _rri.Participant.Team; } }

    public RaceParticipant Participant { get { return _rri.Participant; } }
    public TimeSpan? Runtime { get { return _rri.Runtime; } }
    public TimeSpan? AssignedDeficit { get; set; }
    public bool IsDeficitMode { get; set; }
    public TimeSpan? ScoringTime => IsDeficitMode ? AssignedDeficit : Runtime;
    public TimeSpan? ActualTime => Runtime;
    public double? AssignedPoints { get; set; }
    public bool IsRunPlacement { get; set; }
    public bool PartiallySelected { get; set; }
    public string[] RunPointCells { get; set; } = new string[0];
    public double Points { get { return AssignedPoints ?? _rri.Points; } }
    public string PointsDisplay => Points >= 0 && !double.IsInfinity(Points) && (IsRunPlacement || ResultCode == EResultCode.Normal) ? Points.ToString("0.00") : "–";
    public RunResult.EResultCode ResultCode { get { return _rri.ResultCode; } }

    public RaceResultItem Original { get { return _rri; } }

    private bool _eligible = true;
    public bool Eligible
    {
      get => _eligible;
      set { if (_eligible != value) { _eligible = value; NotifyPropertyChanged(nameof(Consider)); NotifyPropertyChanged(nameof(SelectionStatus)); } }
    }
    public bool IsWoman => char.ToUpperInvariant(Participant.Sex?.Name ?? '\0') == 'W' || char.ToUpperInvariant(Participant.Sex?.Name ?? '\0') == 'F';
    public bool IsMan => char.ToUpperInvariant(Participant.Sex?.Name ?? '\0') == 'M';
    private bool _teamIsRanked = true;
    public bool TeamIsRanked
    {
      get => _teamIsRanked;
      set { if (_teamIsRanked != value) { _teamIsRanked = value; NotifyPropertyChanged(nameof(SelectionStatus)); } }
    }
    public string SelectionStatus => !Eligible ? "Nicht wertbar" : !Consider ? "Nicht gewertet"
      : !TeamIsRanked ? "Ausgewählt (Team ohne Rang)" : PartiallySelected ? "Teilweise gewertet" : "Gewertet";
    public bool Consider
    {
      get => Eligible && _consider.Value;
      set { if (Consider != value && Eligible) ConsiderOverride = value == ConsiderBase ? (bool?)null : value; }
    }
    public bool ConsiderBase
    {
      get => _consider.BaseValue;
      set { if (_consider.BaseValue != value) { _consider.BaseValue = value; NotifyPropertyChanged(); NotifyPropertyChanged("Consider"); NotifyPropertyChanged(nameof(SelectionStatus)); } }
    }
    public bool? ConsiderOverride
    {
      get => _consider.OverrideValue;
      set { if (_consider.OverrideValue != value) { _consider.OverrideValue = value; NotifyPropertyChanged(); NotifyPropertyChanged("Consider"); NotifyPropertyChanged(nameof(SelectionStatus)); } }
    }



    // Following Properties are just there to avoid exceptions in DataGrid thus being mega-slow
    public uint Position { get { return 0; } set { throw new NotImplementedException(); } }
    public TimeSpan? DiffToFirst { get { return null; } set { throw new NotImplementedException(); } }
    public double DiffToFirstPercentage { get { return 0; } set { throw new NotImplementedException(); } }
    public string DisqualText { get { return _rri.DisqualText; } }
    public bool JustModified { get { return false; } }


    #region INotifyPropertyChanged implementation
    public event PropertyChangedEventHandler PropertyChanged;
    // This method is called by the Set accessor of each property.  
    // The CallerMemberName attribute that is applied to the optional propertyName  
    // parameter causes the property name of the caller to be substituted as an argument.  
    protected void NotifyPropertyChanged([CallerMemberName] String propertyName = "")
    {
      PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
    #endregion
  }


  /// <summary>
  /// Represents a team result item for diaply in a data grid
  /// </summary>
  public class TeamResultViewItem : ITeamResultViewListItems, IHasPositions
  {
    public TeamStandingGroupKey StandingGroup { get; internal set; }
    #region Members

    protected Team _team;
    protected List<ITeamResultViewResultsItem> _raceResults;
    protected TimeSpan? _totalTime;
    protected RunResult.EResultCode _resultCode;
    protected string _disqualText;
    protected uint _position;
    protected TimeSpan? _diffToFirst;
    private double _diffToFirstPercentage;
    protected double _points;

    #endregion

    public TeamResultViewItem(Team team)
    {
      _team = team;
      _raceResults = new List<ITeamResultViewResultsItem>();
      _totalTime = null;
      _resultCode = RunResult.EResultCode.Normal;
      _disqualText = null;
      _position = 0;
      _diffToFirst = null;
      _diffToFirstPercentage = 0;
      _points = -1.0;
    }

    /// <summary>
    /// Returns the final time (sum or minimum time depending on the race type)
    /// </summary>
    public TimeSpan? TotalTime
    {
      get { return _totalTime; }
      set { if (_totalTime != value) { _totalTime = value; NotifyPropertyChanged(); } }
    }

    /// <summary>
    /// Returns the final time (sum or minimum time depending on the race type)
    /// </summary>
    public TimeSpan? Runtime
    {
      get { return _totalTime; }
    }

    public RunResult.EResultCode ResultCode
    {
      get { return _resultCode; }
      set { if (_resultCode != value) { _resultCode = value; NotifyPropertyChanged(); } }
    }

    public string DisqualText
    {
      get { return _disqualText; }
      set { if (_disqualText != value) { _disqualText = value; NotifyPropertyChanged(); } }
    }


    /// <summary>
    /// The position within the classement
    /// </summary>
    public uint Position
    {
      get { return _position; }
      set { if (_position != value) { _position = value; NotifyPropertyChanged(); } }
    }

    public TimeSpan? DiffToFirst
    {
      get { return _diffToFirst; }
      set { if (_diffToFirst != value) { _diffToFirst = value; NotifyPropertyChanged(); } }
    }
    public double DiffToFirstPercentage
    {
      get { return _diffToFirstPercentage; }
      set { if (_diffToFirstPercentage != value) { _diffToFirstPercentage = value; NotifyPropertyChanged(); } }
    }


    /// <summary>
    /// The position within the classement
    /// </summary>
    public double Points
    {
      get { return _points; }
      set { if (_points != value) { _points = value; NotifyPropertyChanged(); } }
    }

    public string PointsDisplay => Points >= 0 && !double.IsInfinity(Points) && ResultCode == EResultCode.Normal ? Points.ToString("0.00") : "–";

    public string Name
    {
      get { return _team?.Name; }
    }

    public string Fullname
    {
      get { return _team?.Name; }
    }

    public int ScoredMemberCount { get; set; }
    public TimeSpan? ScoringTime => TotalTime;
    public TimeSpan? ActualTime => TotalTime.HasValue ? (TimeSpan?)TimeSpan.FromTicks(RaceResults.OfType<TeamParticipantItem>().Where(m => m.Consider && m.Runtime.HasValue).Sum(m => m.Runtime.Value.Ticks)) : null;
    public bool HasDefinedPercentage { get; set; }
    public TimeSpan PenaltyTime { get; set; }
    public double RawPoints { get; set; }
    public string[] RunPointCells { get; set; } = new string[0];
    public double PenaltyPoints { get; set; }
    private string _standingStatus = "";
    public string StandingStatus
    {
      get => _standingStatus;
      set { if (_standingStatus != value) { _standingStatus = value; NotifyPropertyChanged(); NotifyPropertyChanged(nameof(SelectionStatus)); } }
    }
    public string SelectionStatus => StandingStatus;
    public bool? ConsiderOverride { get => null; set { } }

    public Team Team
    {
      get { return _team; }
    }


    // Following Properties are just there to avoid exceptions in DataGrid thus being mega-slow
    public bool JustModified { get { return false; } }
    public bool Consider { get { return false; } set { } }
    public object Participant { get { return null; } }


    public override string ToString()
    {
      return string.Format("T: {0} - {1}", Name, TotalTime);
    }

    public void SetRaceResults(List<RaceResultItem> results, ResultSorter<ITeamResultViewResultsItem> comparer)
    {
      foreach (var r in _raceResults.ToList())
      {
        if (!results.Contains(r.Original))
        {
          r.PropertyChanged -= OnRaceResults_PropertyChanged;
          _raceResults.Remove(r);
        }
      }
      foreach (var rri in results)
      {
        var f = _raceResults.FirstOrDefault(r => r.Original == rri);
        if (f == null)
        {
          var tpi = new TeamParticipantItem(rri, _team);
          tpi.PropertyChanged += OnRaceResults_PropertyChanged;
          _raceResults.Add(tpi);
        }
      }
      _raceResults.Sort(comparer);
    }


    TeamResultPenaltyItem _penalty;
    public void AddPenalty(TeamResultPenaltyItem item)
    {
      RemovePenalty();
      _penalty = item;
      _raceResults.Add(item);
    }
    public void RemovePenalty()
    {
      if (_penalty != null)
        _raceResults.Remove(_penalty);
      _penalty = null;
    }

    private void OnRaceResults_PropertyChanged(object sender, PropertyChangedEventArgs e)
    {
      if (e.PropertyName == nameof(TeamParticipantItem.ConsiderOverride) && sender is TeamParticipantItem member)
        PropertyChanged?.Invoke(this, new TeamSelectionChangedEventArgs(member));
    }

    public List<ITeamResultViewResultsItem> RaceResults
    {
      get { return _raceResults; }
    }



    #region INotifyPropertyChanged implementation

    public event PropertyChangedEventHandler PropertyChanged;
    // This method is called by the Set accessor of each property.  
    // The CallerMemberName attribute that is applied to the optional propertyName  
    // parameter causes the property name of the caller to be substituted as an argument.  
    protected void NotifyPropertyChanged([CallerMemberName] String propertyName = "")
    {
      PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    #endregion
  }

  internal sealed class TeamSelectionChangedEventArgs : PropertyChangedEventArgs
  {
    public TeamParticipantItem Item { get; }
    public TeamSelectionChangedEventArgs(TeamParticipantItem item) : base("RaceResults") { Item = item; }
  }

  public class TeamResultPenaltyItem : ITeamResultViewResultsItem
  {
    public TeamStandingGroupKey StandingGroup { get; internal set; }
    protected Team _team;
    protected TimeSpan _time;

    public TeamResultPenaltyItem(TimeSpan time, Team team)
    {
      _time = time;
      _team = team;
    }

    public string Name
    {
      get { return "Strafzeit"; }
    }
    public string Fullname
    {
      get { return "Strafzeit"; }
    }

    public Team Team { get { return _team; } }

    public TimeSpan? ScoringTime => Runtime;
    public TimeSpan? ActualTime => null;

    public TimeSpan? Runtime
    {
      get => _time;
    }

    public EResultCode ResultCode
    {
      get => EResultCode.Normal;
    }


    public bool Consider { get => true; set { } }
    public bool? ConsiderOverride { get => null; set { } }
    public string SelectionStatus => "Strafzeit";

    public RaceResultItem Original
    {
      get => null;
    }

    public RaceParticipant Participant { get => null; }
    public string DisqualText { get => ""; }
    public uint Position { get => 0; set { } }
    public TimeSpan? DiffToFirst { get => null; set { } }
    public double DiffToFirstPercentage { get => 0; set { } }

    public double Points => -1;

    public event PropertyChangedEventHandler PropertyChanged;
  }

}
