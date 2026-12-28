using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Data;

namespace RaceHorologyLib
{

  /// <summary>
  /// Result of importing clubs as teams for the entire competition.
  /// </summary>
  public class ClubTeamAssignmentResult
  {
    public int CreatedTeams { get; internal set; }
    public int AssignedParticipants { get; internal set; }
    public int ReassignedParticipants { get; internal set; }
    public int AlreadyAssigned { get; internal set; }
    public int KeptAssignments { get; internal set; }
    public int WithoutClub { get; internal set; }
    public int AmbiguousParticipants { get; internal set; }
    public int SmallTeams { get; internal set; }
    public int SmallTeamParticipants { get; internal set; }
    public List<string> AmbiguousClubs { get; } = new List<string>();
  }


  public enum TeamAssignmentSource { Club, Nation, Surname }

  public static class ClubTeamAssignment
  {
    /// <summary>
    /// Creates missing teams and assigns participants through the regular data model.
    /// Team assignment is competition-wide, not per race.
    /// </summary>
    public static ClubTeamAssignmentResult Apply(AppDataModel dm, bool overwriteExisting)
    {
      return Apply(dm, overwriteExisting, TeamAssignmentSource.Club);
    }

    public static ClubTeamAssignmentResult Apply(AppDataModel dm, bool overwriteExisting, TeamAssignmentSource source,
      Race race = null, int slot = 1, int minimum = 1)
    {
      Func<Participant, string> key = p => source == TeamAssignmentSource.Nation ? p.Nation : source == TeamAssignmentSource.Surname ? p.Name : p.Club;
      var result = new ClubTeamAssignmentResult();
      var teams = dm.GetTeams(slot);
      var participants = race == null ? dm.GetParticipants().ToList() : race.GetParticipants().Select(r => r.Participant).Distinct().ToList();
      var comparer = StringComparer.OrdinalIgnoreCase;

      var teamsByName = teams.Where(t => !string.IsNullOrWhiteSpace(t.Name))
        .ToLookup(t => t.Name.Trim(), comparer);
      var clubs = participants.Where(p => !string.IsNullOrWhiteSpace(key(p)))
        .GroupBy(p => key(p).Trim(), comparer).ToList();

      result.WithoutClub = participants.Count - clubs.Sum(c => c.Count());
      uint sortPos = teams.Select(t => t.SortPos).DefaultIfEmpty(0U).Max();

      foreach (var club in clubs)
      {
        string teamName = source == TeamAssignmentSource.Surname ? "Familie " + club.Key : club.Key;
        var matches = teamsByName[teamName].ToList();
        // Reuse a unique old unprefixed family team only when its assigned members
        // all have this surname; preserve unrelated manually created teams.
        if (source == TeamAssignmentSource.Surname && matches.Count == 0)
        {
          var legacy = teamsByName[club.Key].Where(t =>
          {
            var assigned = dm.GetParticipants().Where(p => dm.GetTeamAssignment(p, slot) == t).ToList();
            return assigned.Count > 0 && assigned.All(p => comparer.Equals(p.Name?.Trim(), club.Key));
          }).ToList();
          if (legacy.Count == 1) matches = legacy;
          else if (legacy.Count > 1) matches = legacy;
        }
        if (matches.Count > 1)
        {
          // A name alone cannot identify the correct team (e.g. in different groups).
          result.AmbiguousClubs.Add(club.Key);
          result.AmbiguousParticipants += club.Count();
          continue;
        }

        Team team = matches.SingleOrDefault();
        int assignable = club.Count(p => overwriteExisting || dm.GetTeamAssignment(p, slot) == null || dm.GetTeamAssignment(p, slot) == team);
        if (assignable < Math.Max(1, minimum))
        {
          result.SmallTeams++;
          result.SmallTeamParticipants += club.Count();
          continue;
        }
        if (team != null && source == TeamAssignmentSource.Surname && !comparer.Equals(team.Name, teamName)) team.Name = teamName;
        if (team == null)
        {
          if (sortPos < uint.MaxValue)
            sortPos++;
          team = new Team(null, null, teamName, sortPos);
          // Persist the team before assigning it to participants.
          teams.Add(team);
          result.CreatedTeams++;
        }

        foreach (var participant in club)
        {
          if (dm.GetTeamAssignment(participant, slot) == team)
            result.AlreadyAssigned++;
          else if (dm.GetTeamAssignment(participant, slot) == null)
          {
            dm.SetTeamAssignment(participant, slot, team);
            result.AssignedParticipants++;
          }
          else if (overwriteExisting)
          {
            dm.SetTeamAssignment(participant, slot, team);
            result.ReassignedParticipants++;
          }
          else
            result.KeptAssignments++;
        }
      }

      return result;
    }
  }


  /// <summary>Merge a team registry without copying database IDs or importing participants.</summary>
  public sealed class TeamRegistryImportResult
  {
    public int CreatedGroups { get; internal set; }
    public int CreatedTeams { get; internal set; }
    public int ReusedTeams { get; internal set; }
    public int SkippedGroups { get; internal set; }
    public int SkippedTeams { get; internal set; }
    public int AssignedParticipants { get; internal set; }
    public int KeptAssignments { get; internal set; }
    public int UnmatchedParticipants { get; internal set; }
  }

  public static class TeamRegistryImport
  {
    private static string key(string value) => (value ?? "").Trim();
    private static bool same(string a, string b) => StringComparer.OrdinalIgnoreCase.Equals(key(a), key(b));
    private static bool filled(string value) => !string.IsNullOrWhiteSpace(value);
    private static bool validId(string value)
      => filled(value) && key(value) != "-1" && key(value).Any(c => c != '0');
    private static bool conflict(string a, string b) => validId(a) && validId(b) && !same(a, b);

    // Database IDs and start numbers are local to the individual competition, never identities.
    // A verified, unique federation ID may match if names agree and known dates/other IDs do not conflict.
    // Without an ID match use exact full name, birth year and sex, unique in BOTH databases.
    private static bool samePerson(Participant a, Participant b)
    {
      if (!filled(a.Name) || !filled(a.Firstname) || !same(a.Name, b.Name) || !same(a.Firstname, b.Firstname)) return false;
      if (a.Year > 0 && b.Year > 0 && a.Year != b.Year) return false;
      if (a.Sex != null && b.Sex != null && a.Sex.Name != b.Sex.Name) return false;
      if (conflict(a.Code, b.Code) || conflict(a.SvId, b.SvId)) return false;
      if (validId(a.Code) && validId(b.Code) && same(a.Code, b.Code)) return true;
      if (validId(a.SvId) && validId(b.SvId) && same(a.SvId, b.SvId)) return true;
      return a.Year > 0 && a.Year == b.Year && a.Sex != null && b.Sex != null && a.Sex.Name == b.Sex.Name;
    }

    private static uint nextPosition<T>(IEnumerable<T> items) where T : HasSortableName
    {
      uint max = items.Select(t => t.SortPos).DefaultIfEmpty(0U).Max();
      return max == uint.MaxValue ? max : max + 1;
    }

    public static TeamRegistryImportResult Apply(AppDataModel source, int sourceSlot, AppDataModel target, int targetSlot,
      bool assignMatchingParticipants = false)
    {
      if (source == null || target == null || ReferenceEquals(source, target))
        throw new ArgumentException("Quell- und Zielbewerb müssen verschieden sein.");
      if (sourceSlot < 1 || sourceSlot > 3 || targetSlot < 1 || targetSlot > 3)
        throw new ArgumentOutOfRangeException("Wertungsnummer");
      var result = new TeamRegistryImportResult();
      var sourceGroups = source.GetTeamGroups(sourceSlot).OrderBy(g => g.SortPos).ToList();
      var sourceTeams = source.GetTeams(sourceSlot).OrderBy(t => t.SortPos).ToList();
      var targetGroups = target.GetTeamGroups(targetSlot);
      var targetTeams = target.GetTeams(targetSlot);
      var groupMap = new Dictionary<TeamGroup, TeamGroup>();
      var teamMap = new Dictionary<Team, Team>();

      foreach (var group in sourceGroups)
      {
        if (!filled(group.Name) || sourceGroups.Count(g => same(g.Name, group.Name)) != 1)
        { result.SkippedGroups++; continue; }
        var matches = targetGroups.Where(g => same(g.Name, group.Name)).ToList();
        if (matches.Count > 1) { result.SkippedGroups++; continue; }
        var destination = matches.SingleOrDefault();
        if (destination == null)
        {
          destination = new TeamGroup(null, key(group.Name), nextPosition(targetGroups));
          targetGroups.Add(destination);
          if (target.GetDB() is Database && string.IsNullOrEmpty(destination.Id))
            throw new InvalidOperationException("Mannschaftsgruppe konnte nicht gespeichert werden: " + destination.Name);
          result.CreatedGroups++;
        }
        groupMap.Add(group, destination);
      }

      foreach (var team in sourceTeams)
      {
        TeamGroup destinationGroup = null;
        if (!filled(team.Name) || (team.Group != null && !groupMap.TryGetValue(team.Group, out destinationGroup)) ||
            sourceTeams.Count(t => same(t.Name, team.Name) &&
              (t.Group == null ? team.Group == null : team.Group != null && same(t.Group.Name, team.Group.Name))) != 1)
        { result.SkippedTeams++; continue; }
        var matches = targetTeams.Where(t => same(t.Name, team.Name) && ReferenceEquals(t.Group, destinationGroup)).ToList();
        if (matches.Count > 1) { result.SkippedTeams++; continue; }
        var destination = matches.SingleOrDefault();
        if (destination == null)
        {
          destination = new Team(null, null, key(team.Name), nextPosition(targetTeams));
          destination.Group = destinationGroup;
          targetTeams.Add(destination);
          if (target.GetDB() is Database && string.IsNullOrEmpty(destination.Id))
            throw new InvalidOperationException("Mannschaft konnte nicht gespeichert werden: " + destination.Name);
          result.CreatedTeams++;
        }
        else result.ReusedTeams++;
        teamMap.Add(team, destination);
      }

      if (!assignMatchingParticipants) return result;
      var sourceParticipants = source.GetParticipants().ToList();
      var targetParticipants = target.GetParticipants().ToList();
      foreach (var person in sourceParticipants)
      {
        var sourceTeam = source.GetTeamAssignment(person, sourceSlot);
        if (sourceTeam == null) continue;
        if (!teamMap.TryGetValue(sourceTeam, out var team))
        { result.UnmatchedParticipants++; continue; }
        var matches = targetParticipants.Where(p => samePerson(person, p)).ToList();
        if (matches.Count != 1 || sourceParticipants.Count(p => samePerson(p, matches[0])) != 1)
        { result.UnmatchedParticipants++; continue; }
        var destination = matches[0];
        if (target.GetTeamAssignment(destination, targetSlot) != null)
        { result.KeptAssignments++; continue; }
        if (targetSlot > 1 && string.IsNullOrEmpty(destination.Id))
        { result.UnmatchedParticipants++; continue; }
        target.SetTeamAssignment(destination, targetSlot, team);
        result.AssignedParticipants++;
      }
      return result;
    }
  }

  public class TeamsVM
  {
    public ObservableCollection<Team> Items { get; }

    CollectionViewSource _itemsWONewItem; //!< Just there to fill the comboboxes in the DataGrid for the classes, otherwise the "new items placeholder" will appear
    public System.ComponentModel.ICollectionView FilteredItems { get { return _itemsWONewItem.View; } }

    public TeamsVM()
    {
      Items = new ObservableCollection<Team>();

      _itemsWONewItem = new CollectionViewSource();
      _itemsWONewItem.Source = Items;
    }


    public void Clear()
    {
      Items.Clear();
    }

    public void Assign(IList<Team> teams)
    {
      Items.Clear();
      Items.InsertRange(teams);
      Items.Sort(new StdComparer());
    }

    public void Add(IList<Team> teams)
    {
      Items.InsertRange(teams);
      Items.Sort(new StdComparer());
    }


    public bool ContainsSimilar(Team c)
    {
      return Items.Contains(c);
    }


    public bool Merge(Team c)
    {
      if (!ContainsSimilar(c))
      {
        Items.Add(c);
        Items.Sort(new StdComparer());
        return true;
      }

      return false;
    }


    public void Merge(IList<Team> teams)
    {
      foreach (var c in teams)
        Merge(c);
    }
  }

  public class TeamGroupVM
  {
    public ObservableCollection<TeamGroup> Items { get; }

    CollectionViewSource _itemsWONewItem; //!< Just there to fill the comboboxes in the DataGrid for the classes, otherwise the "new items placeholder" will appear
    public System.ComponentModel.ICollectionView FilteredItems { get { return _itemsWONewItem.View; } }

    public TeamGroupVM()
    {
      Items = new ObservableCollection<TeamGroup>();

      _itemsWONewItem = new CollectionViewSource();
      _itemsWONewItem.Source = Items;
    }


    public void Clear()
    {
      Items.Clear();
    }


    public void Assign(IList<TeamGroup> groups)
    {
      Items.Clear();
      Items.InsertRange(groups);
      Items.Sort(new StdComparer());
    }


    public void Add(IList<TeamGroup> groups)
    {
      Items.InsertRange(groups);
      Items.Sort(new StdComparer());
    }


    public bool ContainsSimilar(TeamGroup g)
    {
      return Items.FirstOrDefault(i => i.Name == g.Name) != null;
    }


    public bool Merge(TeamGroup g)
    {
      if (!ContainsSimilar(g))
      {
        Items.Add(g);
        Items.Sort(new StdComparer());
        return true;
      }

      return false;
    }

    public void Merge(IList<TeamGroup> groups)
    {
      foreach (var g in groups)
        Merge(g);
    }

  }


  public class TeamsEditVM
  {
    private AppDataModel _dm;
    private readonly int _slot;
    Dictionary<TeamGroup, TeamGroup> _group2Group;
    Dictionary<Team, Team> _team2Team;


    public TeamGroupVM TeamGroupViewModel { get; }
    public TeamsVM TeamViewModel { get; }


    public TeamsEditVM(AppDataModel dm, int slot = 1)
    {
      _dm = dm;
      _slot = slot;
      _group2Group = new Dictionary<TeamGroup, TeamGroup>();
      _team2Team = new Dictionary<Team, Team>();

      TeamGroupViewModel = new TeamGroupVM();
      TeamViewModel = new TeamsVM();

      initialize();
    }

    private void initialize()
    {
      Clear();

      Import(_dm);
    }


    public void Clear()
    {
      TeamGroupViewModel.Clear();
      TeamViewModel.Clear();

      _group2Group.Clear();
      _team2Team.Clear();
    }

    public void Reset()
    {
      initialize();
    }

    public bool DifferentToDataModel()
    {
      return groupsDifferent() || teamsDifferent();
    }


    public void Import(AppDataModel srcModel)
    {
      var srcTeamGroups = srcModel.GetTeamGroups(_slot);
      var srcTeams = srcModel.GetTeams(_slot);

      foreach (var g1 in srcTeamGroups)
      {
        if (!TeamGroupViewModel.ContainsSimilar(g1))
        {
          TeamGroup g2 = null;
          if (!_group2Group.TryGetValue(g1, out g2))
          {
            g2 = new TeamGroup(g1.Id, g1.Name, g1.SortPos);
            _group2Group.Add(g1, g2);
            TeamGroupViewModel.Merge(g2);
          }
          else
            System.Diagnostics.Debug.Assert(false);
        }
      }

      foreach (var t1 in srcTeams)
      {
        if (!TeamViewModel.ContainsSimilar(t1))
        {
          Team t2 = null;
          if (!_team2Team.TryGetValue(t1, out t2))
          {
            t2 = new Team(
              t1.Id,
              t1.Group == null ? null : _group2Group[t1.Group],
              t1.Name,
              t1.SortPos);
            _team2Team.Add(t1, t2);
            TeamViewModel.Merge(t2);
          }
          else
            System.Diagnostics.Debug.Assert(false);
        }
      }
    }



    public void Store()
    {
      storeGroups();
      storeTeams();
      Reset();
    }

    private void storeGroups()
    {
      // *** Delete removed one
      var toDelete = new List<TeamGroup>();
      foreach (var g2 in _dm.GetTeamGroups(_slot))
      {
        TeamGroup g1 = null;
        _group2Group.TryGetValue(g2, out g1);
        if (g1 == null || TeamGroupViewModel.Items.FirstOrDefault(i => i == g1) == null)
          toDelete.Add(g2);
      }
      foreach (var g in toDelete)
      {
        _dm.GetTeamGroups(_slot).Remove(g);
        _group2Group.Remove(g);
      }

      // *** Update & create new ones
      uint curSortPos = 1;
      foreach (var g1 in TeamGroupViewModel.Items)
      {
        var found = _group2Group.FirstOrDefault(i => i.Value == g1); // Find original
        var g2 = found.Key;
        g2 = _dm.GetTeamGroups(_slot).FirstOrDefault(i => i == g2); // Check if already in DataModel

        if (g2 != null)
        { // Update existing one
          g2.Name = g1.Name;
          g2.SortPos = curSortPos;
        }
        else
        { // Create new one
          var gNew = new TeamGroup(null, g1.Name, curSortPos);
          _dm.GetTeamGroups(_slot).Add(gNew);
          // Remove any old reference and replace with new one
          if (found.Key != null) _group2Group.Remove(found.Key);
          _group2Group.Add(gNew, g1);
        }

        curSortPos++;
      }
    }

    private bool groupsDifferent()
    {
      // *** Check removed one
      foreach (var g2 in _dm.GetTeamGroups(_slot))
      {
        TeamGroup g1 = null;
        _group2Group.TryGetValue(g2, out g1);
        if (g1 == null || TeamGroupViewModel.Items.FirstOrDefault(i => i == g1) == null)
          return true;
      }

      // *** Check updated & new ones
      uint curSortPos = 1;
      foreach (var g1 in TeamGroupViewModel.Items)
      {
        var found = _group2Group.FirstOrDefault(i => i.Value == g1); // Find original
        var g2 = found.Key;
        g2 = _dm.GetTeamGroups(_slot).FirstOrDefault(i => i == g2); // Check if already in DataModel

        if (g2 != null)
        { // Update existing one
          if (g2.Name != g1.Name || g2.SortPos != curSortPos)
            return true;
        }
        else
          return true;

        curSortPos++;
      }

      return false;
    }


    private void storeTeams()
    {
      // Delete removed one
      var toDelete = new List<Team>();
      foreach (var t2 in _dm.GetTeams(_slot))
      {
        Team t1 = null;
        _team2Team.TryGetValue(t2, out t1);
        if (t1 == null || TeamViewModel.Items.FirstOrDefault(i => i == t1) == null)
          toDelete.Add(t2);
      }
      foreach (var t in toDelete)
        _dm.GetTeams(_slot).Remove(t);

      // Update & create new ones
      uint curSortPos = 1;
      foreach (var t1 in TeamViewModel.Items)
      {
        var found = _team2Team.FirstOrDefault(i => i.Value == t1);
        var t2 = found.Key;
        t2 = _dm.GetTeams(_slot).FirstOrDefault(i => i == t2);

        var g2 = _group2Group.FirstOrDefault(i => i.Value == t1.Group);

        if (t2 != null)
        { // Update existing one
          t2.Name = t1.Name;
          t2.Group = g2.Key;
          t2.SortPos = curSortPos;
        }
        else
        { // Create new one
          var tNew = new Team(null, g2.Key, t1.Name, curSortPos);
          _dm.GetTeams(_slot).Add(tNew);
          // Remove any old reference and replace with new one
          if (found.Key != null) _team2Team.Remove(found.Key);
          _team2Team.Add(tNew, t1);
        }

        curSortPos++;
      }
    }

    private bool teamsDifferent()
    {
      // Check removed one
      foreach (var t2 in _dm.GetTeams(_slot))
      {
        Team t1 = null;
        _team2Team.TryGetValue(t2, out t1);
        if (t1 == null || TeamViewModel.Items.FirstOrDefault(i => i == t1) == null)
          return true;
      }

      // Check update & new ones
      uint curSortPos = 1;
      foreach (var t1 in TeamViewModel.Items)
      {
        var found = _team2Team.FirstOrDefault(i => i.Value == t1);  
        var t2 = found.Key;
        t2 = _dm.GetTeams(_slot).FirstOrDefault(i => i == t2);

        var g2 = _group2Group.FirstOrDefault(i => i.Value == t1.Group);

        if (t2 != null)
        { 
          if (t2.Name != t1.Name
              || t2.Group != g2.Key
              || t2.SortPos != curSortPos)
            return true;
        }
        else
          return true;

        curSortPos++;
      }

      return false;
    }
  }
}