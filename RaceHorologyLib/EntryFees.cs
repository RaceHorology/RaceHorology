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
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;

namespace RaceHorologyLib
{
  public enum DepositMode { None, PerBib, Fixed, FixedNation } // Fixed retains the old value and now means club.
  public enum FeeGrouping { Club, Nation, Team }
  public enum IndividualFeeMode { Flat, Class, Group, Category }

  public class RaceEntryFees
  {
    [JsonIgnore] public Dictionary<FeeKind, FeeExemptionRules> IndependentExemptions;
    public Dictionary<string, decimal> Classes = new Dictionary<string, decimal>();
    public Dictionary<string, decimal> GroupRates = new Dictionary<string, decimal>();
    public Dictionary<string, decimal> CategoryRates = new Dictionary<string, decimal>();
    public bool IndividualEnabled;
    public IndividualFeeMode IndividualMode;
    public decimal DefaultAmount;
    public bool TeamEnabled;
    public Dictionary<string, decimal> TeamRates = new Dictionary<string, decimal>();
    public Dictionary<string, Dictionary<string, decimal>> TeamOverrides = new Dictionary<string, Dictionary<string, decimal>>();
    public DepositMode DepositMode;
    public decimal DepositAmount;
    public bool ExemptDeposit;
    // Null means the old/global club exemption list.
    public List<string> ExemptClubs;
    public List<string> ExemptNations = new List<string>();
    // Scoring ID -> team IDs (never display names).
    public Dictionary<string, List<string>> ExemptTeams = new Dictionary<string, List<string>>();
    // Older files default to exempting the team members' individual fees too.
    public bool TeamExemptionFeeOnly;
    // Payment marks are independent of exemptions and apply to the current race roster.
    public List<string> PaidClubs = new List<string>();
    public List<string> PaidNations = new List<string>();
    public Dictionary<string, List<string>> PaidTeams = new Dictionary<string, List<string>>();
    public bool PaidDeposit;
    public bool TeamPaymentFeeOnly;
    public decimal ClassFee(string id) => IndividualMode == IndividualFeeMode.Class && Classes.TryGetValue(id ?? "", out var value) ? value : DefaultAmount;
    public decimal IndividualFee(RaceParticipant person)
    {
      if (!IndividualEnabled) return 0m;
      if (IndividualMode == IndividualFeeMode.Class) return ClassFee(person.Class?.Id);
      if (IndividualMode == IndividualFeeMode.Group && GroupRates.TryGetValue(person.Group?.Id ?? "", out var group)) return group;
      if (IndividualMode == IndividualFeeMode.Category && CategoryRates.TryGetValue(person.Sex?.Name.ToString() ?? "", out var category)) return category;
      return DefaultAmount;
    }
    public decimal FeeForClass(ParticipantClass cls)
    {
      if (!IndividualEnabled) return 0m;
      if (IndividualMode == IndividualFeeMode.Class) return ClassFee(cls.Id);
      if (IndividualMode == IndividualFeeMode.Group && GroupRates.TryGetValue(cls.Group?.Id ?? "", out var group)) return group;
      if (IndividualMode == IndividualFeeMode.Category && CategoryRates.TryGetValue(cls.Sex?.Name.ToString() ?? "", out var category)) return category;
      return DefaultAmount;
    }
    public decimal TeamFee(string scoringId, string teamId)
    {
      if (!TeamEnabled) return 0m;
      if (TeamOverrides.TryGetValue(scoringId, out var overrides) && overrides.TryGetValue(teamId, out var amount))
        return amount;
      return TeamRates.TryGetValue(scoringId, out var rate) ? rate : 0m;
    }
    public bool HasTeamFees => TeamEnabled && (TeamRates.Values.Any(x => x > 0) || TeamOverrides.Values.Any(x => x.Values.Any(v => v > 0)));
    public bool HasDeposit => DepositMode != DepositMode.None && DepositAmount > 0;
    public RaceEntryFees Copy() => JsonConvert.DeserializeObject<RaceEntryFees>(JsonConvert.SerializeObject(this));
    public void UpgradeLegacy()
    {
      DefaultAmount = Classes.TryGetValue("", out var common) ? common : 0m;
      IndividualMode = Classes.Values.Any(v => v != DefaultAmount) ? IndividualFeeMode.Class : IndividualFeeMode.Flat;
      IndividualEnabled = Classes.Values.Any(v => v > 0);
      TeamEnabled = TeamRates.Values.Any(v => v > 0) || TeamOverrides.Values.Any(x => x.Values.Any(v => v > 0));
    }
  }

  // Payment selections inherit independently of the tariff configuration.
  // The actual amounts are recorded for each race, not recomputed on printing.
  public class FeePaymentSelection
  {
    public List<string> Clubs = new List<string>(), Nations = new List<string>();
    public Dictionary<string, List<string>> Teams = new Dictionary<string, List<string>>();
    public bool Deposit, TeamOnly;
    public static FeePaymentSelection From(RaceEntryFees fees) => new FeePaymentSelection {
      Clubs = new List<string>(fees.PaidClubs ?? new List<string>()),
      Nations = new List<string>(fees.PaidNations ?? new List<string>()),
      Teams = (fees.PaidTeams ?? new Dictionary<string, List<string>>()).ToDictionary(p => p.Key, p => new List<string>(p.Value ?? new List<string>())),
      Deposit = fees.PaidDeposit, TeamOnly = fees.TeamPaymentFeeOnly
    };
    [JsonIgnore] public bool HasMarks => Clubs.Count > 0 || Nations.Count > 0 || Teams.Values.Any(t => t.Count > 0);
    public FeePaymentSelection Copy() => From(AsFees());
    public RaceEntryFees AsFees() { var fees = new RaceEntryFees(); Apply(fees); return fees; }
    public void Apply(RaceEntryFees fees)
    {
      fees.PaidClubs = new List<string>(Clubs); fees.PaidNations = new List<string>(Nations);
      fees.PaidTeams = Teams.ToDictionary(p => p.Key, p => new List<string>(p.Value));
      fees.PaidDeposit = Deposit; fees.TeamPaymentFeeOnly = TeamOnly;
    }
    public bool SameAs(FeePaymentSelection other) => other != null && Deposit == other.Deposit && TeamOnly == other.TeamOnly &&
      new HashSet<string>(Clubs, StringComparer.OrdinalIgnoreCase).SetEquals(other.Clubs) &&
      new HashSet<string>(Nations, StringComparer.OrdinalIgnoreCase).SetEquals(other.Nations) &&
      Teams.Count == other.Teams.Count && Teams.All(p => other.Teams.TryGetValue(p.Key, out var ids) &&
        new HashSet<string>(p.Value, StringComparer.Ordinal).SetEquals(ids));
  }

  public class FeePaymentSnapshot
  {
    public Dictionary<string, decimal> Amounts = new Dictionary<string, decimal>(StringComparer.Ordinal);
    public FeePaymentSnapshot Copy() => new FeePaymentSnapshot { Amounts = new Dictionary<string, decimal>(Amounts, StringComparer.Ordinal) };
    public decimal Paid(string key, decimal due) => Amounts.TryGetValue(key, out var value) ? Math.Min(due, Math.Max(0m, value)) : 0m;
  }

  public class EntryFeeSettings
  {
    public const string StorageKey = "EntryFees_v1";
    public const string DefaultScoringId = "legacy-team";
    public string NativeRace;
    public List<string> ExemptClubs = new List<string>();
    public RaceEntryFees Global;
    public Dictionary<string, RaceEntryFees> Races = new Dictionary<string, RaceEntryFees>();
    public Dictionary<string, decimal> NativeProjection;
    public FeePaymentSelection GlobalPayment;
    public Dictionary<string, FeePaymentSelection> LocalPayments = new Dictionary<string, FeePaymentSelection>();
    public Dictionary<string, FeePaymentSnapshot> GlobalPaymentAmounts = new Dictionary<string, FeePaymentSnapshot>();
    public Dictionary<string, FeePaymentSnapshot> LocalPaymentAmounts = new Dictionary<string, FeePaymentSnapshot>();
    [JsonIgnore] public bool PaymentMigrationPending { get; private set; }

    public FeeSections Sections;
    public FeePaymentSelection PaymentForRace(Race.ERaceType race) => Sections != null ? new FeePaymentSelection() : GlobalPayment == null ?
      FeePaymentSelection.From(ForRace(race)) : LocalPayments.TryGetValue(race.ToString(), out var selection) ? selection : GlobalPayment;
    [JsonIgnore] public FeePaymentSelection PaymentGlobal => GlobalPayment ?? FeePaymentSelection.From(Global ?? new RaceEntryFees());
    public FeePaymentSnapshot PaymentAmountsForRace(Race.ERaceType race)
    {
      if (Sections != null) return Sections.CombinedPayments(race);
      if (GlobalPayment == null) return null; // Transitional old configuration/API, captured on explicit save.
      var key = race.ToString();
      var amounts = LocalPayments.ContainsKey(key) ? LocalPaymentAmounts : GlobalPaymentAmounts;
      return amounts.TryGetValue(key, out var snapshot) ? snapshot : new FeePaymentSnapshot();
    }
    public bool HasPaymentOverride(Race.ERaceType race) => Sections != null ? Sections.HasLocalPayments(race) : LocalPayments.ContainsKey(race.ToString());
    public void ClearPaymentOverride(Race.ERaceType race)
    {
      LocalPayments.Remove(race.ToString()); LocalPaymentAmounts.Remove(race.ToString());
      Sections?.ClearPayments(race);
    }

    // Legacy data may contain only payment selections. Retain the selections but
    // freeze the amounts calculated from the current roster on the next save.
    public void EnsurePayments(AppDataModel dm)
    {
      if (GlobalPayment != null) return;
      GlobalPayment = FeePaymentSelection.From(Global ?? new RaceEntryFees());
      foreach (var race in dm.GetRaces())
      {
        string key = race.RaceType.ToString();
        var legacy = FeePaymentSelection.From(ForRace(race.RaceType));
        GlobalPaymentAmounts[key] = EntryFeeCalculation.CapturePayments(race, this, GlobalPayment, null, null, true);
        if (!legacy.SameAs(GlobalPayment))
        {
          LocalPayments[key] = legacy;
          LocalPaymentAmounts[key] = EntryFeeCalculation.CapturePayments(race, this, legacy, null, null, true);
        }
      }
    }

    public void UpdatePayments(AppDataModel dm, Race race, FeePaymentSelection selection, bool reconfirm = false)
    {
      if (Sections != null) throw new InvalidOperationException("Bitte Zahlungen je Gebührenart erfassen.");
      EnsurePayments(dm);
      if (race == null)
      {
        var previous = GlobalPayment;
        if (selection.SameAs(previous) && !reconfirm) return;
        foreach (var r in dm.GetRaces())
        {
          var key = r.RaceType.ToString();
          GlobalPaymentAmounts.TryGetValue(key, out var old);
          GlobalPaymentAmounts[key] = EntryFeeCalculation.CapturePayments(r, this, selection, previous, old, reconfirm);
        }
        GlobalPayment = selection.Copy();
        GlobalPayment.Apply(Global); // compatibility with earlier RH versions
      }
      else
      {
        string key = race.RaceType.ToString();
        var previous = PaymentForRace(race.RaceType);
        if (selection.SameAs(previous) && !reconfirm) return;
        if (selection.SameAs(GlobalPayment) && !reconfirm)
        { ClearPaymentOverride(race.RaceType); return; }
        var old = PaymentAmountsForRace(race.RaceType);
        LocalPaymentAmounts[key] = EntryFeeCalculation.CapturePayments(race, this, selection, previous, old, reconfirm);
        LocalPayments[key] = selection.Copy();
      }
    }
    public static bool SameTariffs(RaceEntryFees a, RaceEntryFees b)
    {
      var left = a.Copy(); var right = b.Copy();
      var empty = new FeePaymentSelection(); empty.Apply(left); empty.Apply(right);
      void normalize(RaceEntryFees f)
      {
        f.ExemptClubs = (f.ExemptClubs ?? new List<string>()).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        f.ExemptNations = (f.ExemptNations ?? new List<string>()).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        f.ExemptTeams = (f.ExemptTeams ?? new Dictionary<string, List<string>>()).ToDictionary(p => p.Key, p => p.Value.OrderBy(id => id, StringComparer.Ordinal).ToList());
      }
      normalize(left); normalize(right);
      return Newtonsoft.Json.Linq.JToken.DeepEquals(Newtonsoft.Json.Linq.JToken.FromObject(left), Newtonsoft.Json.Linq.JToken.FromObject(right));
    }

    public RaceEntryFees ForRace(Race.ERaceType race)
    {
      return Sections != null ? Sections.Effective(this, race) : Races.TryGetValue(race.ToString(), out var fees) ? fees : Global ?? new RaceEntryFees();
    }
    public bool HasOverride(Race.ERaceType race) => Sections != null ? Sections.HasLocalConfig(race) : Races.ContainsKey(race.ToString());
    public void SetOverride(Race.ERaceType race, RaceEntryFees fees)
    {
      if (fees == null) { Races.Remove(race.ToString()); Sections?.ClearConfig(race); }
      else Races[race.ToString()] = fees;
    }
    public bool IsExempt(string club, RaceEntryFees fees = null) => !string.IsNullOrWhiteSpace(club) &&
      (fees?.ExemptClubs ?? Global?.ExemptClubs ?? ExemptClubs).Any(c => string.Equals(c.Trim(), club.Trim(), global::System.StringComparison.OrdinalIgnoreCase));

    public bool IsClubOrNationExempt(RaceParticipant person, RaceEntryFees fees) =>
      IsExempt(person.Club, fees) || (!string.IsNullOrWhiteSpace(person.Nation) &&
      (fees.ExemptNations ?? new List<string>()).Any(n => string.Equals(n.Trim(), person.Nation.Trim(), global::System.StringComparison.OrdinalIgnoreCase)));

    public bool IsTeamExempt(string scoringId, string teamId, RaceEntryFees fees) =>
      scoringId != null && teamId != null && fees.ExemptTeams != null &&
      fees.ExemptTeams.TryGetValue(scoringId, out var ids) && ids != null && ids.Contains(teamId, StringComparer.Ordinal);

    public bool IsParticipantExempt(RaceParticipant person, RaceEntryFees fees,
      IEnumerable<TeamFeeRegistration> registrations = null)
    {
      if (fees.IndependentExemptions != null)
        return fees.IndependentExemptions[FeeKind.Individual].Matches(FeeUnit.ForPerson(person, registrations));
      if (IsClubOrNationExempt(person, fees)) return true;
      if (fees.TeamExemptionFeeOnly) return false;
      if (registrations != null)
        return registrations.Any(t => IsTeamExempt(t.ScoringId, t.SelectionId, fees) &&
          t.Members != null && t.Members.Any(p => p == person || (p.Id != null && p.Id == person.Id)));
      return person.Team != null && IsTeamExempt(DefaultScoringId, EntryFeeCalculation.TeamSelectionId(person.Team), fees);
    }

    private static bool matchesPayment(List<string> names, string name) =>
      !string.IsNullOrWhiteSpace(name) && names != null &&
      names.Any(n => string.Equals(n?.Trim(), name.Trim(), global::System.StringComparison.OrdinalIgnoreCase));

    public bool IsTeamPaid(string scoringId, string teamId, RaceEntryFees fees) =>
      scoringId != null && teamId != null && fees.PaidTeams != null &&
      fees.PaidTeams.TryGetValue(scoringId, out var ids) && ids != null && ids.Contains(teamId, StringComparer.Ordinal);

    public bool IsParticipantPaid(RaceParticipant person, RaceEntryFees fees,
      IEnumerable<TeamFeeRegistration> registrations = null)
    {
      if (matchesPayment(fees.PaidClubs, person.Club) || matchesPayment(fees.PaidNations, person.Nation)) return true;
      if (fees.TeamPaymentFeeOnly) return false;
      if (registrations != null)
        return registrations.Any(t => IsTeamPaid(t.ScoringId, t.SelectionId, fees) &&
          t.Members != null && t.Members.Any(p => p == person || (p.Id != null && p.Id == person.Id)));
      return person.Team != null && IsTeamPaid(DefaultScoringId, EntryFeeCalculation.TeamSelectionId(person.Team), fees);
    }

    public static EntryFeeSettings Load(AppDataModel dm)
    {
      var db = dm.GetDB();
      var raw = db.GetKeyValue(StorageKey);
      var settings = string.IsNullOrEmpty(raw) ? new EntryFeeSettings() : JsonConvert.DeserializeObject<EntryFeeSettings>(raw);
      if (settings == null) throw new InvalidOperationException("Nenngelddaten sind ungültig.");
      var native = (db as Database)?.ReadNativeEntryFees() ?? new Dictionary<string, decimal>();
      if (settings.Global == null)
      {
        // Migrate old per-race settings without changing amounts in existing races.
        var primary = settings.NativeRace ?? dm.GetRaces().FirstOrDefault()?.RaceType.ToString();
        var global = primary != null && settings.Races.TryGetValue(primary, out var existing) ? existing.Copy() : new RaceEntryFees();
        global.Classes = new Dictionary<string, decimal>(native);
        global.UpgradeLegacy();
        global.ExemptClubs = new List<string>(settings.ExemptClubs);
        settings.Global = global;
        var oldKeys = new HashSet<string>(settings.Races.Keys);
        foreach (var key in settings.Races.Keys.ToList())
        {
          if (key == primary) { settings.Races.Remove(key); continue; }
          var local = settings.Races[key];
          local.UpgradeLegacy();
          local.ExemptClubs = new List<string>(settings.ExemptClubs);
          if (JsonConvert.SerializeObject(local) == JsonConvert.SerializeObject(global)) settings.Races.Remove(key);
        }
        if (!string.IsNullOrEmpty(raw))
          foreach (var race in dm.GetRaces())
            if (race.RaceType.ToString() != primary && !oldKeys.Contains(race.RaceType.ToString()))
              settings.SetOverride(race.RaceType, new RaceEntryFees { ExemptClubs = new List<string>(settings.ExemptClubs) });
      }
      else if (settings.NativeProjection != null && native.Any(p => settings.NativeProjection.TryGetValue(p.Key, out var old) && old != p.Value))
      {
        // External changes in DSV-Alpin become global class-level settings.
        settings.Global.Classes = new Dictionary<string, decimal>(native);
        settings.Global.DefaultAmount = native.TryGetValue("", out var common) ? common : 0m;
        settings.Global.IndividualMode = IndividualFeeMode.Class;
        settings.Global.IndividualEnabled = native.Values.Any(x => x > 0);
      }
      // Resolve old numeric team selections to guarded IDs on upgrade. Unknown
      // stored selections remain visible but must never match a new team.
      if (settings.Sections == null) settings.GuardTeamSelections(dm);
      if (settings.Sections == null && settings.GlobalPayment == null && (FeePaymentSelection.From(settings.Global).HasMarks ||
        settings.Races.Values.Any(f => FeePaymentSelection.From(f).HasMarks)))
      {
        settings.EnsurePayments(dm);
        settings.PaymentMigrationPending = true;
      }
      return settings;
    }

    private void GuardTeamSelections(AppDataModel dm)
    {
      var choices = EntryFeeCalculation.TeamChoices(dm);
      void guard(Dictionary<string, List<string>> selected)
      {
        if (selected == null || !selected.TryGetValue(DefaultScoringId, out var ids) || ids == null) return;
        for (int i = 0; i < ids.Count; i++)
        {
          if (ids[i].Contains("|")) continue;
          var team = choices.FirstOrDefault(t => t.ScoringId == DefaultScoringId && t.TeamId == ids[i]);
          ids[i] = team != null ? team.SelectionId : ids[i] + "|unavailable";
        }
      }
      foreach (var f in new[] { Global }.Concat(Races.Values))
      {
        guard(f.ExemptTeams);
        if (GlobalPayment == null) guard(f.PaidTeams);
      }
    }

    private Dictionary<string, decimal> BuildNativeProjection(AppDataModel dm)
    {
      var projection = new Dictionary<string, decimal> { [""] = Global.IndividualEnabled ? Global.DefaultAmount : 0m };
      foreach (var cls in dm.GetParticipantClasses()) projection[cls.Id] = Global.FeeForClass(cls);
      return projection;
    }

    public bool NeedsNativeProjection(AppDataModel dm)
    {
      // Do not create RH-specific fee settings merely by saving unrelated configuration.
      if (Global == null || NativeProjection == null) return false;
      var expected = BuildNativeProjection(dm);
      return expected.Count != NativeProjection.Count ||
        expected.Any(p => !NativeProjection.TryGetValue(p.Key, out var old) || old != p.Value);
    }

    public void Save(AppDataModel dm)
    {
      if (!(dm.GetDB() is Database native))
        throw new InvalidOperationException("Nenngeldspeicherung benötigt eine MDB.");
      if (Global == null) throw new InvalidOperationException("Globale Nenngelder fehlen.");
      if (Sections == null) { GuardTeamSelections(dm); EnsurePayments(dm); }
      var projection = BuildNativeProjection(dm);
      NativeProjection = projection;
      NativeRace = null;
      native.SaveEntryFees(this, projection);
      PaymentMigrationPending = false;
      dm.NotifyEntryFeesChanged();
    }
  }

  // Registration snapshot, independent of start/result status. The parallel scoring
  // feature can supply further stable scoring IDs and member lists through this type.
  public class TeamFeeRegistration
  {
    public string ScoringId, ScoringName, TeamId, TeamName;
    public string GuardedId, TeamGroupName, DisplayName;
    public string SelectionId => GuardedId ?? TeamId;
    public string Label => DisplayName ?? TeamName;
    public List<RaceParticipant> Members;
  }

  public class FeeInvoice
  {
    public string Name;
    public List<RaceParticipant> Participants = new List<RaceParticipant>();
    public List<KeyValuePair<string, decimal>> TeamCharges = new List<KeyValuePair<string, decimal>>();
    public HashSet<string> ExemptTeamCharges = new HashSet<string>();
    public bool IsTeamOnly;
    public bool IsTeamOnlyExempt;
    public bool IsDepositOnly;
    public List<RaceParticipant> DepositMembers = new List<RaceParticipant>();
    public Dictionary<RaceParticipant, decimal> ParticipantPaid = new Dictionary<RaceParticipant, decimal>();
    // Only the participant actually charged for a physical bib owns its amount.
    // The per-participant breakdown and invoice total use the same allocation.
    public Dictionary<RaceParticipant, decimal> ParticipantDeposit = new Dictionary<RaceParticipant, decimal>();
    public Dictionary<RaceParticipant, decimal> ParticipantDepositPaid = new Dictionary<RaceParticipant, decimal>();
    public Dictionary<string, decimal> TeamPaidAmounts = new Dictionary<string, decimal>();
    public List<RaceParticipant> TeamMembers = new List<RaceParticipant>();
    public decimal IndividualTotal, Deposit;
    public decimal IndividualPaid, TeamPaid, DepositPaid;
    public decimal TeamTotal => TeamCharges.Sum(c => c.Value);
    public decimal Total => IndividualTotal + TeamTotal;
    public List<uint> Bibs => Participants.Where(p => p.StartNumber > 0).Select(p => p.StartNumber).Distinct().OrderBy(n => n).ToList();
  }

  // Each independently billable kind has separate tariff, exemptions and receipt
  // overrides. A receipt is an amount per actual charge, never a dynamic group mark.
  public enum FeeKind { Individual, Team, Deposit }

  public class FeeUnit
  {
    public Race Race;
    public string Key, Caption, ShortCaption;
    public decimal Due;
    public List<string> Clubs = new List<string>(), Nations = new List<string>(), Teams = new List<string>();
    public static string Org(string name) => (name ?? "").Trim().ToUpperInvariant();
    public static string TeamId(string scoring, string id) => "T:" + JsonConvert.SerializeObject(new[] { scoring, id });
    public static FeeUnit ForPerson(RaceParticipant p, IEnumerable<TeamFeeRegistration> teams = null)
    {
      var u = new FeeUnit { Race = p.Race, Key = EntryFeeCalculation.personKey(p),
        Caption = p.Fullname + " (" + p.Year + ")", ShortCaption = p.Fullname + " (" + p.Year + ")" };
      if (!string.IsNullOrWhiteSpace(p.Club)) u.Clubs.Add(Org(p.Club));
      if (!string.IsNullOrWhiteSpace(p.Nation)) u.Nations.Add(Org(p.Nation));
      if (teams != null)
        u.Teams.AddRange(teams.Where(t => t.Members.Any(m => m.Id == p.Id)).Select(t => TeamId(t.ScoringId, t.SelectionId)));
      else if (p.Team != null) u.Teams.Add(TeamId(EntryFeeSettings.DefaultScoringId, EntryFeeCalculation.TeamSelectionId(p.Team)));
      return u;
    }
    public static Dictionary<RaceParticipant,FeeUnit> ForRoster(Race race, List<TeamFeeRegistration> teams)
    {
      var result = race.GetParticipants().ToDictionary(p=>p,p=>{
        // An empty collection suppresses the fallback to the legacy team property.
        return ForPerson(p,Enumerable.Empty<TeamFeeRegistration>());
      });
      var byId = result.Keys.ToLookup(p=>p.Id);
      foreach (var team in teams)
      {
        string id=TeamId(team.ScoringId,team.SelectionId);
        foreach (var memberId in team.Members.Select(p=>p.Id).Distinct())
          foreach (var p in byId[memberId]) result[p].Teams.Add(id);
      }
      return result;
    }
    public static FeeUnit ForUnregistered(Participant p)
    {
      var u = new FeeUnit { Key=EntryFeeCalculation.personKey(p), Caption=p.Fullname+" ("+p.Year+") – nicht gemeldet",
        ShortCaption=p.Fullname+" ("+p.Year+") – nicht gemeldet" };
      if (!string.IsNullOrWhiteSpace(p.Club)) u.Clubs.Add(Org(p.Club));
      if (!string.IsNullOrWhiteSpace(p.Nation)) u.Nations.Add(Org(p.Nation));
      if (p.Team!=null) u.Teams.Add(TeamId(EntryFeeSettings.DefaultScoringId,EntryFeeCalculation.TeamSelectionId(p.Team)));
      return u;
    }
    public static FeeUnit ForTeam(TeamFeeRegistration t)
    {
      var u = new FeeUnit { Key = EntryFeeCalculation.teamKey(t), Caption = t.Label, Race = t.Members.FirstOrDefault()?.Race };
      u.Teams.Add(u.Key);
      // A team is only automatically selected by an organization if all members belong to it.
      if (t.Members.Count > 0)
      {
        var club = Org(t.Members[0].Club); var nation = Org(t.Members[0].Nation);
        if (club.Length > 0 && t.Members.All(p => Org(p.Club) == club)) u.Clubs.Add(club);
        if (nation.Length > 0 && t.Members.All(p => Org(p.Nation) == nation)) u.Nations.Add(nation);
      }
      return u;
    }
    public static FeeUnit ForOrganization(FeeGrouping group, string name)
    {
      var u = new FeeUnit { Key = EntryFeeCalculation.depositKey(group, name), Caption = name };
      if (group == FeeGrouping.Club) u.Clubs.Add(Org(name)); else u.Nations.Add(Org(name));
      return u;
    }
  }

  public class FeeExemptionRules
  {
    public List<string> Clubs = new List<string>(), Nations = new List<string>(), Teams = new List<string>();
    // Explicit overrides take priority over overlapping group rules.
    public Dictionary<string, bool> Units = new Dictionary<string, bool>();
    public bool GroupMatch(FeeUnit u) => u.Clubs.Any(Clubs.Contains) || u.Nations.Any(Nations.Contains) || u.Teams.Any(Teams.Contains);
    public bool Matches(FeeUnit u) => Units.TryGetValue(u.Key, out var value) ? value : GroupMatch(u);
    public FeeExemptionRules Copy() => new FeeExemptionRules {
      Clubs = new List<string>(Clubs), Nations = new List<string>(Nations), Teams = new List<string>(Teams),
      Units = new Dictionary<string,bool>(Units)
    };
    public void SetUnit(FeeUnit unit, bool value)
    {
      if (GroupMatch(unit) == value) Units.Remove(unit.Key); else Units[unit.Key] = value;
    }
    public void SetGroup(int group, string key, IEnumerable<FeeUnit> units, bool value)
    {
      var list = group == 0 ? Clubs : group == 1 ? Nations : Teams;
      if (value) { if (!list.Contains(key)) list.Add(key); } else list.Remove(key);
      foreach (var u in units) SetUnit(u, value);
    }
    public bool SameAs(FeeExemptionRules other) =>
      new HashSet<string>(Clubs).SetEquals(other.Clubs) && new HashSet<string>(Nations).SetEquals(other.Nations) &&
      new HashSet<string>(Teams).SetEquals(other.Teams) && Units.Count == other.Units.Count &&
      Units.All(p => other.Units.TryGetValue(p.Key, out var value) && p.Value == value);
  }

  public class FeeReviewRow
  {
    public string Caption, Signature;
  }

  public class FeeSections
  {
    public static readonly FeeKind[] Kinds = { FeeKind.Individual, FeeKind.Team, FeeKind.Deposit };
    public Dictionary<FeeKind, FeeExemptionRules> GlobalRules = new Dictionary<FeeKind, FeeExemptionRules>();
    public Dictionary<string, Dictionary<FeeKind, FeeExemptionRules>> LocalRules = new Dictionary<string, Dictionary<FeeKind, FeeExemptionRules>>();
    public Dictionary<string, Dictionary<FeeKind, RaceEntryFees>> LocalTariffs = new Dictionary<string, Dictionary<FeeKind, RaceEntryFees>>();
    public Dictionary<string, FeePaymentSnapshot> GlobalReceipts = new Dictionary<string, FeePaymentSnapshot>();
    public Dictionary<string, Dictionary<FeeKind, FeePaymentSnapshot>> LocalReceipts = new Dictionary<string, Dictionary<FeeKind, FeePaymentSnapshot>>();
    public Dictionary<string, Dictionary<string, FeeReviewRow>> Reviewed = new Dictionary<string, Dictionary<string, FeeReviewRow>>();

    private static Dictionary<FeeKind,T> map<T>(Dictionary<string, Dictionary<FeeKind,T>> all, string key)
    {
      if (!all.TryGetValue(key, out var result)) all[key] = result = new Dictionary<FeeKind,T>();
      return result;
    }
    private static T local<T>(Dictionary<string, Dictionary<FeeKind,T>> all, string race, FeeKind kind) where T : class =>
      race != null && all.TryGetValue(race, out var m) && m.TryGetValue(kind, out var v) ? v : null;
    public FeeExemptionRules Rules(string race, FeeKind kind) => local(LocalRules, race, kind) ??
      (GlobalRules.TryGetValue(kind, out var v) ? v : new FeeExemptionRules());
    public void SetRules(string race, FeeKind kind, FeeExemptionRules rules)
    {
      if (race == null) GlobalRules[kind] = rules.Copy();
      else if (rules.SameAs(Rules(null,kind))) map(LocalRules,race).Remove(kind);
      else map(LocalRules,race)[kind] = rules.Copy();
    }
    public static bool IsKind(string key, FeeKind kind) => kind == FeeKind.Individual ? key.StartsWith("P:") :
      kind == FeeKind.Team ? key.StartsWith("T:") : key.StartsWith("B:") || key.StartsWith("D:");
    private FeePaymentSnapshot basePayments(string race) => GlobalReceipts.TryGetValue(race, out var v) ? v : new FeePaymentSnapshot();
    public FeePaymentSnapshot Receipts(string race, FeeKind kind, bool global = false)
    {
      return (global ? null : local(LocalReceipts,race,kind)) ??
        new FeePaymentSnapshot { Amounts = basePayments(race).Amounts.Where(p => IsKind(p.Key,kind)).ToDictionary(p => p.Key,p => p.Value) };
    }
    public FeePaymentSnapshot CombinedPayments(Race.ERaceType race) => new FeePaymentSnapshot {
      Amounts = Kinds.SelectMany(k => Receipts(race.ToString(),k).Amounts).ToDictionary(p => p.Key,p => p.Value) };
    // Hot-path lookup: do not copy/filter an entire receipt dictionary for one row.
    public decimal ReceiptAmount(string race, FeeKind kind, string key, bool global = false)
    {
      if (!IsKind(key,kind)) return 0m;
      var snapshot = global ? null : local(LocalReceipts,race,kind);
      if (snapshot == null) GlobalReceipts.TryGetValue(race,out snapshot);
      return snapshot != null && snapshot.Amounts.TryGetValue(key,out var value) ? value : 0m;
    }
    public void SetReceipt(string race, FeeKind kind, string key, decimal due, bool paid, bool global) =>
      SetReceipts(race,kind,new[] { new KeyValuePair<string,decimal?>(key,paid ? (decimal?)due : null) },global);
    // Copy/compare once per race and fee kind, rather than once per athlete.
    // null removes a mark; non-positive values do not create or overwrite one.
    public void SetReceipts(string race, FeeKind kind, IEnumerable<KeyValuePair<string,decimal?>> edits, bool global)
    {
      var changes=edits.ToList();
      if (changes.Count==0) return;
      var snapshot = Receipts(race,kind,global).Copy();
      foreach (var edit in changes)
      {
        if (edit.Value.HasValue && edit.Value.Value>0m) snapshot.Amounts[edit.Key]=edit.Value.Value;
        else if (!edit.Value.HasValue) snapshot.Amounts.Remove(edit.Key);
      }
      if (global)
      {
        var all = basePayments(race).Copy();
        foreach (var id in all.Amounts.Keys.Where(k => IsKind(k,kind)).ToList()) all.Amounts.Remove(id);
        foreach (var item in snapshot.Amounts) all.Amounts[item.Key] = item.Value;
        GlobalReceipts[race] = all;
      }
      else
      {
        var inherited = Receipts(race,kind,true).Amounts;
        if (snapshot.Amounts.Count == inherited.Count && snapshot.Amounts.All(item => inherited.TryGetValue(item.Key,out var value) && value == item.Value))
          map(LocalReceipts,race).Remove(kind);
        else map(LocalReceipts,race)[kind] = snapshot;
      }
    }
    public bool HasLocalConfig(Race.ERaceType race) =>
      (LocalRules.TryGetValue(race.ToString(),out var r) && r.Count > 0) ||
      (LocalTariffs.TryGetValue(race.ToString(),out var t) && t.Count > 0);
    public bool HasLocalPayments(Race.ERaceType race) => LocalReceipts.TryGetValue(race.ToString(), out var p) && p.Count > 0;
    public void ClearConfig(Race.ERaceType race) { LocalRules.Remove(race.ToString()); LocalTariffs.Remove(race.ToString()); }
    public void ClearPayments(Race.ERaceType race) => LocalReceipts.Remove(race.ToString());
    public static void CopyTariff(RaceEntryFees target, RaceEntryFees source, FeeKind kind)
    {
      switch (kind)
      {
        case FeeKind.Individual:
          target.IndividualEnabled = source.IndividualEnabled; target.IndividualMode = source.IndividualMode; target.DefaultAmount = source.DefaultAmount;
          target.Classes = new Dictionary<string, decimal>(source.Classes);
          target.GroupRates = new Dictionary<string, decimal>(source.GroupRates);
          target.CategoryRates = new Dictionary<string, decimal>(source.CategoryRates); break;
        case FeeKind.Team:
          target.TeamEnabled = source.TeamEnabled; target.TeamRates = new Dictionary<string,decimal>(source.TeamRates);
          target.TeamOverrides = source.TeamOverrides.ToDictionary(p => p.Key,p => new Dictionary<string,decimal>(p.Value)); break;
        case FeeKind.Deposit:
          target.DepositMode = source.DepositMode; target.DepositAmount = source.DepositAmount; break;
      }
    }
    public static bool SameTariff(RaceEntryFees a, RaceEntryFees b, FeeKind kind)
    {
      // Compare only the relevant values; equal-to-default explicit class
      // amounts are equivalent to inherited entries, as in the old JSON check.
      bool same(Dictionary<string,decimal> x,Dictionary<string,decimal> y) =>
        x.Count==y.Count && x.All(p=>y.TryGetValue(p.Key,out var value)&&value==p.Value);
      bool rates(Dictionary<string,decimal> x,Dictionary<string,decimal> y,decimal common) =>
        x.Count(p=>p.Value!=common)==y.Count(p=>p.Value!=common) &&
        x.Where(p=>p.Value!=common).All(p=>y.TryGetValue(p.Key,out var value)&&value==p.Value);
      if(kind==FeeKind.Deposit) return a.DepositMode==b.DepositMode&&a.DepositAmount==b.DepositAmount;
      if(kind==FeeKind.Team) return a.TeamEnabled==b.TeamEnabled&&same(a.TeamRates,b.TeamRates)&&
        a.TeamOverrides.Count==b.TeamOverrides.Count&&a.TeamOverrides.All(p=>b.TeamOverrides.TryGetValue(p.Key,out var values)&&same(p.Value,values));
      return a.IndividualEnabled==b.IndividualEnabled&&a.IndividualMode==b.IndividualMode&&a.DefaultAmount==b.DefaultAmount&&
        rates(a.Classes,b.Classes,a.DefaultAmount)&&rates(a.GroupRates,b.GroupRates,a.DefaultAmount)&&rates(a.CategoryRates,b.CategoryRates,a.DefaultAmount);
    }
    public void SetTariff(EntryFeeSettings settings, string race, FeeKind kind, RaceEntryFees edited)
    {
      if (race == null) CopyTariff(settings.Global, edited,kind);
      else if (SameTariff(settings.Global,edited,kind)) map(LocalTariffs,race).Remove(kind);
      else
      {
        var copy = new RaceEntryFees(); CopyTariff(copy,edited,kind);
        map(LocalTariffs,race)[kind] = copy;
      }
    }
    public RaceEntryFees Effective(EntryFeeSettings settings, Race.ERaceType race)
    {
      var result = settings.Global.Copy();
      foreach (var kind in Kinds)
      {
        var tariff = local(LocalTariffs,race.ToString(),kind);
        if (tariff != null) CopyTariff(result,tariff,kind);
      }
      result.IndependentExemptions = Kinds.ToDictionary(k=>k,k=>Rules(race.ToString(),k));
      return result;
    }

    private static FeeExemptionRules LegacyRules(EntryFeeSettings settings, RaceEntryFees fees, FeeKind kind)
    {
      var r = new FeeExemptionRules();
      if (kind == FeeKind.Deposit && !fees.ExemptDeposit) return r;
      var clubs = (fees.ExemptClubs ?? settings.Global.ExemptClubs ?? settings.ExemptClubs).Select(FeeUnit.Org).ToList();
      var nations = (fees.ExemptNations ?? new List<string>()).Select(FeeUnit.Org).ToList();
      if (kind == FeeKind.Deposit && fees.DepositMode == DepositMode.Fixed) { r.Clubs = clubs; return r; }
      if (kind == FeeKind.Deposit && fees.DepositMode == DepositMode.FixedNation) { r.Nations = nations; return r; }
      r.Clubs = clubs; r.Nations = nations;
      if (kind == FeeKind.Team || !fees.TeamExemptionFeeOnly)
        r.Teams = (fees.ExemptTeams ?? new Dictionary<string,List<string>>()).SelectMany(p => (p.Value??new List<string>()).Select(id => FeeUnit.TeamId(p.Key,id))).ToList();
      return r;
    }

    private static bool LegacyPaymentDiff(FeePaymentSelection a, FeePaymentSelection b, FeeKind kind)
    {
      if (kind == FeeKind.Team)
        return a.Teams.Count != b.Teams.Count || a.Teams.Any(p=>!b.Teams.TryGetValue(p.Key,out var ids)||!new HashSet<string>(p.Value).SetEquals(ids));
      if (kind == FeeKind.Deposit && a.Deposit != b.Deposit) return true;
      if (kind == FeeKind.Deposit && !a.Deposit && !b.Deposit) return false;
      var x=a.Copy(); var y=b.Copy(); x.Deposit=y.Deposit=false;
      if(x.TeamOnly) x.Teams.Clear(); if(y.TeamOnly) y.Teams.Clear();
      x.TeamOnly=y.TeamOnly=false;
      return !x.SameAs(y);
    }

    public static void Ensure(EntryFeeSettings settings, AppDataModel model)
    {
      if (settings.Sections != null) return;
      settings.EnsurePayments(model);
      var section = new FeeSections();
      foreach (var kind in Kinds) section.GlobalRules[kind] = LegacyRules(settings,settings.Global,kind);
      foreach (var race in model.GetRaces())
      {
        string key = race.RaceType.ToString();
        var fees = settings.ForRace(race.RaceType);
        foreach (var kind in Kinds)
        {
          section.SetTariff(settings,key,kind,fees);
          var rule = LegacyRules(settings,fees,kind);
          // Preserve existing mixed-team/organization exemptions on migration.
          if (kind == FeeKind.Team)
            foreach (var team in EntryFeeCalculation.Registrations(race))
              if (EntryFeeCalculation.TeamExempt(settings,fees,team)) rule.SetUnit(FeeUnit.ForTeam(team),true);
          if (kind == FeeKind.Deposit && fees.ExemptDeposit && (fees.DepositMode == DepositMode.Fixed || fees.DepositMode == DepositMode.FixedNation))
          {
            var basis = fees.DepositMode == DepositMode.Fixed ? FeeGrouping.Club : FeeGrouping.Nation;
            foreach (var g in race.GetParticipants().GroupBy(p => EntryFeeCalculation.Label(p,basis),StringComparer.OrdinalIgnoreCase))
              rule.SetUnit(FeeUnit.ForOrganization(basis,g.Key),g.All(p=>settings.IsParticipantExempt(p,fees,EntryFeeCalculation.Registrations(race))));
          }
          section.SetRules(key,kind,rule);
        }
        if (settings.GlobalPaymentAmounts.TryGetValue(key,out var global)) section.GlobalReceipts[key] = global.Copy();
        var effective = settings.PaymentAmountsForRace(race.RaceType);
        if (settings.LocalPayments.ContainsKey(key) && effective != null)
          foreach (var kind in Kinds)
          {
            var sub = effective.Amounts.Where(p=>IsKind(p.Key,kind)).ToDictionary(p=>p.Key,p=>p.Value);
            var inherited = section.Receipts(key,kind,true).Amounts;
            if (LegacyPaymentDiff(settings.GlobalPayment,settings.LocalPayments[key],kind) ||
                sub.Count != inherited.Count || sub.Any(p=>!inherited.TryGetValue(p.Key,out var v)||v!=p.Value))
              map(section.LocalReceipts,key)[kind] = new FeePaymentSnapshot { Amounts = sub };
          }
      }
      settings.Sections = section;
      // Preserve current catalog as migration baseline; historic roster is unavailable.
      foreach (var race in model.GetRaces()) section.Reviewed[race.RaceType.ToString()] = ReviewRows(race,settings);
    }

    // Exemption catalog (per participant for bib deposits) or payment catalog
    // (per actual numbered bib, team, individual, or organization).
    public static List<FeeUnit> Units(Race race, EntryFeeSettings settings, RaceEntryFees fees, FeeKind kind, bool payment)
    {
      var teams = EntryFeeCalculation.Registrations(race);
      // Team and fixed-organization catalogs do not need per-participant units.
      if (kind == FeeKind.Team)
        return teams.Select(t => { var u = FeeUnit.ForTeam(t); u.Due = EntryFeeCalculation.TeamExempt(settings,fees,t) ? 0m : fees.TeamFee(t.ScoringId,t.TeamId); return u; }).ToList();
      if (kind == FeeKind.Deposit && fees.DepositMode == DepositMode.None) return new List<FeeUnit>();
      if (kind == FeeKind.Deposit && fees.DepositMode != DepositMode.PerBib)
      {
        var basis = fees.DepositMode == DepositMode.Fixed ? FeeGrouping.Club : FeeGrouping.Nation;
        return race.GetParticipants().GroupBy(p=>EntryFeeCalculation.Label(p,basis),StringComparer.OrdinalIgnoreCase).Select(g=>{
          var u=FeeUnit.ForOrganization(basis,g.Key); u.Race=race;
          bool liableGroup=fees.IndependentExemptions!=null ? !fees.IndependentExemptions[FeeKind.Deposit].Matches(u) :
            g.Any(p=>!EntryFeeCalculation.DepositPersonExempt(settings,fees,p,teams));
          u.Due=liableGroup ? fees.DepositAmount : 0m; return u; }).ToList();
      }
      var roster=FeeUnit.ForRoster(race,teams);
      if (kind == FeeKind.Individual)
        return race.GetParticipants().Select(p=>{
          var u=roster[p];
          u.Due=fees.IndependentExemptions!=null
            ? (fees.IndependentExemptions[FeeKind.Individual].Matches(u)?0m:fees.IndividualFee(p))
            : EntryFeeCalculation.Individual(settings,fees,p,teams);
          return u;
        }).ToList();
      if (!payment) return race.GetParticipants().Select(p=>roster[p]).ToList();
      var liable=fees.IndependentExemptions!=null
        ? race.GetParticipants().Where(p=>!fees.IndependentExemptions[FeeKind.Deposit].Matches(roster[p])).ToList()
        : EntryFeeCalculation.Liable(race,settings,fees,teams);
      var numbered=liable.Where(p=>p.StartNumber>0).GroupBy(p=>p.StartNumber).Select(g=>{
        var people=g.Select(p=>roster[p]).ToList();
        return new FeeUnit { Race=race, Key=EntryFeeCalculation.bibKey(g), Due=fees.DepositAmount,
          Caption=string.Join(" / ",people.Select(p=>p.Caption))+" – StNr. "+g.Key,
          ShortCaption=string.Join(" / ",people.Select(p=>p.Caption)),
          Clubs=people.SelectMany(p=>p.Clubs).Distinct().Where(id=>people.All(p=>p.Clubs.Contains(id))).ToList(),
          Nations=people.SelectMany(p=>p.Nations).Distinct().Where(id=>people.All(p=>p.Nations.Contains(id))).ToList(),
          Teams=people.SelectMany(p=>p.Teams).Distinct().Where(id=>people.All(p=>p.Teams.Contains(id))).ToList() };
      }).ToList();
      var actual=new HashSet<RaceParticipant>(liable.Where(p=>p.StartNumber>0));
      foreach(var p in race.GetParticipants().Where(p=>!actual.Contains(p)))
      {
        var u=roster[p];
        u.Key="B:inactive:"+u.Key;
        u.Caption+=p.StartNumber==0?" – keine Startnummer":" – kautionsbefreit";
        numbered.Add(u);
      }
      return numbered;
    }

    public static Dictionary<string,FeeReviewRow> ReviewRows(Race race, EntryFeeSettings settings)
    {
      var fees=settings.ForRace(race.RaceType); var result=new Dictionary<string,FeeReviewRow>();
      foreach (var p in race.GetParticipants())
      {
        var id=EntryFeeCalculation.personKey(p);
        result[id]=new FeeReviewRow { Caption=p.Fullname, Signature=JsonConvert.SerializeObject(new {
          p.Club,p.Nation,Team=p.Team==null?null:EntryFeeCalculation.TeamSelectionId(p.Team),
          Class=p.Class?.Id, Group=p.Group?.Id, Sex=p.Sex?.Name.ToString(),
          Bib=fees.DepositMode==DepositMode.PerBib?p.StartNumber:0u }) };
      }
      foreach (var kind in Kinds)
        foreach (var u in Units(race,settings,fees,kind,true))
          result["charge:"+kind+":"+u.Key]=new FeeReviewRow { Caption=u.Caption+" – "+(kind==FeeKind.Individual?"Nenngeld":kind==FeeKind.Team?"Mannschaftsnenngeld":"Kaution"),
            Signature=u.Due.ToString(CultureInfo.InvariantCulture) };
      return result;
    }
    private static bool SameReviewRow(FeeReviewRow a, FeeReviewRow b) =>
      a==null ? b==null : b!=null && a.Signature==b.Signature;
    private static bool RosterChanged(Dictionary<string,FeeReviewRow> old, Dictionary<string,FeeReviewRow> now) =>
      old.Keys.Concat(now.Keys).Distinct().Any(k=>!k.StartsWith("charge:") &&
        !SameReviewRow(old.TryGetValue(k,out var previous)?previous:null,now.TryGetValue(k,out var current)?current:null));

    // Record intentionally edited settings without acknowledging any externally
    // changed roster. BeforeEdit is the calculation before editing the fees.
    public void RebaseReview(Race race,EntryFeeSettings settings,Dictionary<string,FeeReviewRow> beforeEdit,bool confirmed)
    {
      var key=race.RaceType.ToString();
      var afterEdit=ReviewRows(race,settings);
      if (confirmed || !Reviewed.TryGetValue(key,out var reviewed) || !RosterChanged(reviewed,beforeEdit))
      {
        Reviewed[key]=afterEdit;
        return;
      }
      var rebased=new Dictionary<string,FeeReviewRow>(afterEdit);
      foreach(var id in reviewed.Keys.Concat(beforeEdit.Keys).Distinct())
      {
        reviewed.TryGetValue(id,out var previous);
        beforeEdit.TryGetValue(id,out var initial);
        afterEdit.TryGetValue(id,out var final);
        if(SameReviewRow(previous,initial)) continue;
        // A charge changed by the explicit fee edit is handled by that edit,
        // not an additional review. Unchanged externally affected charges
        // retain their old comparison, just like unresolved roster changes.
        if(id.StartsWith("charge:") && !SameReviewRow(initial,final)) continue;
        if(previous==null) { rebased.Remove(id); continue; }
        if(!id.StartsWith("charge:") && initial!=null && final!=null && !SameReviewRow(initial,final))
        {
          // A deposit-mode change can intentionally add/remove the Bib field's
          // significance. Preserve other externally changed field values.
          try
          {
            var oldFields=Newtonsoft.Json.Linq.JObject.Parse(previous.Signature);
            var initialFields=Newtonsoft.Json.Linq.JObject.Parse(initial.Signature);
            var finalFields=Newtonsoft.Json.Linq.JObject.Parse(final.Signature);
            if(!Newtonsoft.Json.Linq.JToken.DeepEquals(initialFields["Bib"],finalFields["Bib"]))
              oldFields["Bib"]=finalFields["Bib"]?.DeepClone();
            rebased[id]=new FeeReviewRow { Caption=previous.Caption,Signature=oldFields.ToString(Formatting.None) };
            continue;
          }
          catch(JsonException) { /* retain older comparison if it cannot be normalized */ }
        }
        rebased[id]=previous;
      }
      Reviewed[key]=rebased;
    }

    public List<string> Changes(Race race, EntryFeeSettings settings, Dictionary<string,FeeReviewRow> beforeEdit=null)
    {
      var now=beforeEdit??ReviewRows(race,settings);
      if (!Reviewed.TryGetValue(race.RaceType.ToString(),out var old))
        return now.Keys.Any(k=>!k.StartsWith("charge:"))?new List<string>{"Neue Meldeliste: "+race.RaceType}:new List<string>();
      // Paid-charge differences alone may result from an intentionally changed
      // fee or from a prior version's stale calculation baseline. Only a
      // changed registration merits the roster-review dialog.
      if (!RosterChanged(old,now)) return new List<string>();
      var receipts=CombinedPayments(race.RaceType).Amounts;
      bool relevant(string key)
      {
        if (!key.StartsWith("charge:")) return true;
        int split=key.IndexOf(':',7);
        return split>=0 && receipts.TryGetValue(key.Substring(split+1),out var paid) && paid>0m;
      }
      // Existing MDB snapshots already contain these fields as JSON. Resolve
      // stored IDs to human-readable names where possible, without replacing
      // the comparison baseline or changing charge identity.
      string rosterDetail(FeeReviewRow before, FeeReviewRow after)
      {
        if (before == null || after == null) return "";
        if (string.IsNullOrEmpty(before.Signature) || string.IsNullOrEmpty(after.Signature))
          return " (Meldedaten geändert; älterer Vergleichsstand)";
        try
        {
          var previous = Newtonsoft.Json.Linq.JObject.Parse(before.Signature);
          var current = Newtonsoft.Json.Linq.JObject.Parse(after.Signature);
          var model = race.GetDataModel();
          string value(string field, Newtonsoft.Json.Linq.JObject data)
          {
            var token = data[field];
            string raw = token == null || token.Type == Newtonsoft.Json.Linq.JTokenType.Null ? null : token.ToString();
            if (string.IsNullOrWhiteSpace(raw)) return "(ohne Zuordnung)";
            if (field == "Class") return model.GetParticipantClasses().FirstOrDefault(c=>c.Id==raw)?.Name ?? ("ID "+raw);
            if (field == "Group") return model.GetParticipantGroups().FirstOrDefault(c=>c.Id==raw)?.Name ?? ("ID "+raw);
            if (field == "Sex") return model.GetParticipantCategories().FirstOrDefault(c=>c.Name.ToString()==raw)?.PrettyName ?? raw;
            if (field == "Bib") return raw=="0" ? "(keine/ohne Kautionszuordnung)" : raw;
            if (field == "Team")
            {
              int split = raw.IndexOf('|');
              if (split >= 0)
              {
                try
                {
                  var parts = Newtonsoft.Json.Linq.JArray.Parse(raw.Substring(split+1));
                  if (parts.Count==0) return raw;
                  string name = (string)parts[0], group = parts.Count>2 ? (string)parts[2] : null;
                  return string.IsNullOrWhiteSpace(group) ? name : name+" ("+group+")";
                }
                catch (JsonException) { return raw; }
              }
            }
            return raw;
          }
          var fields = new[] {
            new KeyValuePair<string,string>("Club","Verein"),
            new KeyValuePair<string,string>("Nation","Verband/Nation"),
            new KeyValuePair<string,string>("Team","Mannschaft"),
            new KeyValuePair<string,string>("Class","Klasse"),
            new KeyValuePair<string,string>("Group","Gruppe"),
            new KeyValuePair<string,string>("Sex","Kategorie"),
            new KeyValuePair<string,string>("Bib","Startnummer (Kaution)")
          };
          var reasons = new List<string>();
          foreach (var field in fields)
          {
            if (Newtonsoft.Json.Linq.JToken.DeepEquals(previous[field.Key],current[field.Key])) continue;
            string from = value(field.Key,previous), to = value(field.Key,current);
            reasons.Add(field.Value+": "+from+" → "+to+(from==to?" (Zuordnung geändert)":""));
          }
          return reasons.Count>0 ? " ("+string.Join("; ",reasons)+")" : " (Meldedaten geändert)";
        }
        catch (JsonException) { return " (Meldedaten geändert; älterer Vergleichsstand)"; }
      }
      // A guarded participant key changes on edits to name, year or category.
      // Keep old/new charge identities separate, but explain the underlying
      // roster change instead of presenting it as an unexplained registration.
      Newtonsoft.Json.Linq.JArray identity(string key)
      {
        if (!key.StartsWith("P:")) return null;
        try
        {
          var fields=Newtonsoft.Json.Linq.JArray.Parse(key.Substring(2));
          return fields.Count==5 ? fields : null;
        }
        catch (JsonException) { return null; }
      }
      Dictionary<string,string> uniqueIdentities(IEnumerable<string> keys) => keys.Select(k=>new { Key=k, Identity=identity(k) })
        .Where(x=>x.Identity!=null && !string.IsNullOrEmpty((string)x.Identity[0]))
        .GroupBy(x=>(string)x.Identity[0]).Where(g=>g.Count()==1).ToDictionary(g=>g.Key,g=>g.Single().Key);
      Dictionary<string,string> oldIdentities=null, currentIdentities=null;
      string identityDetail(string key, bool added)
      {
        var current=identity(key);
        if (current==null) return "";
        string id=(string)current[0];
        if (string.IsNullOrEmpty(id)) return "";
        var otherMap=added?(oldIdentities??(oldIdentities=uniqueIdentities(old.Keys))):
          (currentIdentities??(currentIdentities=uniqueIdentities(now.Keys)));
        if (!otherMap.TryGetValue(id,out var otherKey) || otherKey==key)
          return added ? " (neu gemeldet)" : " (nicht mehr gemeldet)";
        var other=identity(otherKey);
        if (other==null) return "";
        if (!added) return " (bisherige Teilnehmeridentität; Zahlungen bleiben unverändert)";
        var labels=new[]{"","Nachname","Vorname","Jahrgang","Kategorie"};
        var changes=new List<string>();
        for(int i=1;i<labels.Length;i++)
          if(!Newtonsoft.Json.Linq.JToken.DeepEquals(other[i],current[i]))
            changes.Add(labels[i]+": "+(string)other[i]+" → "+(string)current[i]);
        return changes.Count==0 ? " (Teilnehmeridentität geändert)" : " (Stammdaten geändert: "+string.Join("; ",changes)+")";
      }
      string detail(string key,FeeReviewRow before,FeeReviewRow after)
      {
        var row=after??before;
        string text=(before==null?"Neu: ":after==null?"Entfallen: ":"Geändert: ")+row.Caption;
        if (key.StartsWith("charge:"))
        {
          decimal parse(FeeReviewRow item) => item!=null && decimal.TryParse(item.Signature,NumberStyles.Number,CultureInfo.InvariantCulture,out var amount)?amount:0m;
          int split=key.IndexOf(':',7);
          receipts.TryGetValue(key.Substring(split+1),out var paid);
          text+=" ("+EntryFeeCalculation.Money(parse(before))+" → "+EntryFeeCalculation.Money(parse(after))+
            "; vorab "+EntryFeeCalculation.Money(paid)+", offen "+EntryFeeCalculation.Money(Math.Max(0m,parse(after)-paid))+")";
        }
        else if (before != null && after != null) text += rosterDetail(before,after);
        else text += identityDetail(key,before==null);
        return text;
      }
      return now.Where(p=>relevant(p.Key)&&(!old.TryGetValue(p.Key,out var before)||before.Signature!=p.Value.Signature))
        .Select(p=>detail(p.Key,old.TryGetValue(p.Key,out var before)?before:null,p.Value))
        .Concat(old.Where(p=>relevant(p.Key)&&!now.ContainsKey(p.Key)).Select(p=>detail(p.Key,p.Value,null))).Distinct().ToList();
    }
  }

  public static class EntryFeeCalculation
  {
    public static string Money(decimal amount) => amount.ToString("N2", CultureInfo.GetCultureInfo("de-DE")) + " €";
    public static decimal Individual(EntryFeeSettings settings, RaceEntryFees fees, RaceParticipant p, IEnumerable<TeamFeeRegistration> registrations = null) =>
      settings.IsParticipantExempt(p, fees, registrations) ? 0m : fees.IndividualFee(p);

    private static string key(params string[] values) => JsonConvert.SerializeObject(values);
    // Name/group guard prevents a reused native ID from silently matching a
    // former team after an external edit. Renaming requires re-confirmation.
    public static string TeamSelectionId(Team team) => (team.Id ?? team.Name) + "|" +
      key(team.Name, team.Group?.Id, team.Group?.Name);
    public static string personKey(RaceParticipant p) => personKey(p.Participant);
    public static string personKey(Participant p) => "P:" + key(p.Id, p.Name, p.Firstname,
      p.Year.ToString(CultureInfo.InvariantCulture), p.Sex?.Name.ToString());
    public static string teamKey(TeamFeeRegistration t) => "T:" + key(t.ScoringId, t.SelectionId);
    public static string depositKey(FeeGrouping basis, string name) => "D:" + key(basis.ToString(), name.ToUpperInvariant());
    public static string bibKey(IEnumerable<RaceParticipant> people) => "B:" + key(people.Select(personKey).OrderBy(k => k, StringComparer.Ordinal).ToArray());
    public static FeeGrouping DepositGrouping(RaceEntryFees fees, FeeGrouping reportGrouping) =>
      fees.DepositMode == DepositMode.Fixed ? FeeGrouping.Club : fees.DepositMode == DepositMode.FixedNation ? FeeGrouping.Nation :
      reportGrouping == FeeGrouping.Team ? FeeGrouping.Club : reportGrouping;
    public static bool TeamExempt(EntryFeeSettings settings, RaceEntryFees fees, TeamFeeRegistration team) =>
      fees.IndependentExemptions != null ? fees.IndependentExemptions[FeeKind.Team].Matches(FeeUnit.ForTeam(team)) :
      settings.IsTeamExempt(team.ScoringId, team.SelectionId, fees) || team.Members.All(p => settings.IsClubOrNationExempt(p, fees));
    public static bool DepositPersonExempt(EntryFeeSettings settings, RaceEntryFees fees, RaceParticipant p, List<TeamFeeRegistration> teams) =>
      fees.IndependentExemptions == null ? fees.ExemptDeposit && settings.IsParticipantExempt(p, fees, teams) :
      fees.DepositMode == DepositMode.PerBib ? fees.IndependentExemptions[FeeKind.Deposit].Matches(FeeUnit.ForPerson(p, teams)) :
      fees.IndependentExemptions[FeeKind.Deposit].Matches(FeeUnit.ForOrganization(fees.DepositMode == DepositMode.Fixed ? FeeGrouping.Club : FeeGrouping.Nation,
        Label(p, fees.DepositMode == DepositMode.Fixed ? FeeGrouping.Club : FeeGrouping.Nation)));
    public static List<RaceParticipant> Liable(Race race, EntryFeeSettings settings, RaceEntryFees fees, List<TeamFeeRegistration> teams) =>
      race.GetParticipants().Where(p => !DepositPersonExempt(settings, fees, p, teams)).ToList();

    public static FeePaymentSnapshot CapturePayments(Race race, EntryFeeSettings settings, FeePaymentSelection selection,
      FeePaymentSelection previous, FeePaymentSnapshot old, bool reconfirm)
    {
      var fees = settings.ForRace(race.RaceType);
      var teams = Registrations(race);
      var currentRules = selection.AsFees();
      var oldRules = (previous ?? new FeePaymentSelection()).AsFees();
      var result = !selection.HasMarks || reconfirm ? new FeePaymentSnapshot() : old?.Copy() ?? new FeePaymentSnapshot();
      void record(string id, decimal due, bool selected, bool wasSelected)
      {
        if (!selected) { result.Amounts.Remove(id); return; }
        if (reconfirm || !wasSelected)
        {
          if (due > 0m) result.Amounts[id] = due;
          else result.Amounts.Remove(id);
        }
        // If a member was added under an already checked organization, no new
        // money is assumed received until that selection is confirmed again.
      }
      bool selectedPerson(RaceParticipant p, RaceEntryFees rules) => settings.IsParticipantPaid(p, rules, teams);
      foreach (var p in race.GetParticipants())
        record(personKey(p), Individual(settings, fees, p, teams), selectedPerson(p, currentRules), selectedPerson(p, oldRules));
      foreach (var t in teams)
        record(teamKey(t), TeamExempt(settings, fees, t) ? 0m : fees.TeamFee(t.ScoringId, t.TeamId),
          settings.IsTeamPaid(t.ScoringId, t.SelectionId, currentRules), settings.IsTeamPaid(t.ScoringId, t.SelectionId, oldRules));
      var liable = Liable(race, settings, fees, teams);
      if (fees.HasDeposit)
      {
        var basis = DepositGrouping(fees, FeeGrouping.Club);
        if (fees.DepositMode == DepositMode.PerBib)
          foreach (var bib in liable.Where(p => p.StartNumber > 0).GroupBy(p => p.StartNumber))
            record(bibKey(bib), fees.DepositAmount, currentRules.PaidDeposit && bib.All(p => selectedPerson(p, currentRules)),
              oldRules.PaidDeposit && bib.All(p => selectedPerson(p, oldRules)));
        else
          foreach (var group in liable.GroupBy(p => Label(p, basis), StringComparer.OrdinalIgnoreCase))
            record(depositKey(basis, group.Key), fees.DepositAmount, currentRules.PaidDeposit && group.All(p => selectedPerson(p, currentRules)),
              oldRules.PaidDeposit && group.All(p => selectedPerson(p, oldRules)));
      }
      if (!selection.Deposit)
        foreach (var id in result.Amounts.Keys.Where(k => k.StartsWith("D:") || k.StartsWith("B:")).ToList()) result.Amounts.Remove(id);
      return result;
    }

    public static decimal UnallocatedPayment(Race race, EntryFeeSettings settings)
    {
      var snapshot = settings.PaymentAmountsForRace(race.RaceType);
      if (snapshot == null) return 0m;
      var invoices = Calculate(race, settings, FeeGrouping.Club);
      return Math.Max(0m, snapshot.Amounts.Values.Sum() - invoices.Sum(g => g.IndividualPaid + g.TeamPaid + g.DepositPaid));
    }

    public static List<TeamFeeRegistration> Registrations(Race race)
    {
      var registrations = race.GetParticipants().Where(p => p.Team != null)
        .GroupBy(p => TeamSelectionId(p.Team), StringComparer.Ordinal)
        .Select(g => new TeamFeeRegistration {
          ScoringId = EntryFeeSettings.DefaultScoringId, ScoringName = "Mannschaftswertung",
          TeamId = g.First().Team.Id ?? g.First().Team.Name, GuardedId = g.Key, TeamName = g.First().Team.Name,
          TeamGroupName = g.First().Team.Group?.Name, Members = g.ToList()
        }).ToList();
      return DisambiguateTeams(registrations);
    }
    private static List<TeamFeeRegistration> DisambiguateTeams(List<TeamFeeRegistration> teams)
    {
      foreach (var group in teams.GroupBy(t => t.ScoringId + "\u0001" + t.TeamName, StringComparer.OrdinalIgnoreCase))
        foreach (var team in group)
          team.DisplayName = group.Count() > 1 ? team.TeamName + " (" +
            (string.IsNullOrWhiteSpace(team.TeamGroupName) ? "" : team.TeamGroupName + ", ") + "ID " + team.TeamId + ")" : team.TeamName;
      return teams;
    }

    // Catalog uses the same registration source as calculation/reporting. A later
    // scoring integration only needs to extend Registrations with its stable IDs.
    public static List<TeamFeeRegistration> TeamChoices(AppDataModel model)
    {
      var configured = model.GetTeams().Select(t => new TeamFeeRegistration {
        ScoringId = EntryFeeSettings.DefaultScoringId, ScoringName = "Mannschaftswertung",
        TeamId = t.Id ?? t.Name, GuardedId = TeamSelectionId(t), TeamName = t.Name, TeamGroupName = t.Group?.Name, Members = new List<RaceParticipant>()
      });
      return DisambiguateTeams(model.GetRaces().SelectMany(r => Registrations(r)).Concat(configured)
        .GroupBy(t => new { t.ScoringId, t.SelectionId }).Select(g => g.First())
        .OrderBy(t => t.ScoringName).ThenBy(t => t.TeamName).ToList());
    }

    public static string Label(RaceParticipant p, FeeGrouping grouping)
    {
      var name = grouping == FeeGrouping.Club ? p.Club : grouping == FeeGrouping.Nation ? p.Nation : p.Team?.Name;
      return string.IsNullOrWhiteSpace(name) ? "(ohne Zuordnung)" : name.Trim();
    }

    public static List<FeeInvoice> Calculate(Race race, EntryFeeSettings settings, FeeGrouping grouping,
      IEnumerable<TeamFeeRegistration> registrations = null)
    {
      var fees = settings.ForRace(race.RaceType);
      var teams = (registrations ?? Registrations(race)).ToList();
      var rules = settings.PaymentForRace(race.RaceType).AsFees();
      var snapshot = settings.PaymentAmountsForRace(race.RaceType);
      var groups = new Dictionary<string, FeeInvoice>(StringComparer.OrdinalIgnoreCase);
      FeeInvoice get(string id, string name)
      {
        if (!groups.TryGetValue(id, out var invoice)) groups[id] = invoice = new FeeInvoice { Name = name };
        return invoice;
      }
      string ownerKey(RaceParticipant p) => grouping == FeeGrouping.Team && p.Team != null ?
        "team:" + TeamSelectionId(p.Team) : "group:" + Label(p, grouping);
      FeeInvoice owner(RaceParticipant p) => get(ownerKey(p),
        grouping == FeeGrouping.Team && p.Team != null ?
          teams.FirstOrDefault(t => t.SelectionId == TeamSelectionId(p.Team))?.Label ?? Label(p, grouping) : Label(p, grouping));
      decimal received(string k, decimal due, bool selected) => snapshot == null ? (selected ? due : 0m) : snapshot.Paid(k, due);
      bool personPaid(RaceParticipant p) => settings.IsParticipantPaid(p, rules, teams);
      foreach (var p in race.GetParticipants().OrderBy(p => p.StartNumber == 0).ThenBy(p => p.StartNumber).ThenBy(p => p.Fullname))
      {
        var invoice = owner(p);
        invoice.Participants.Add(p);
        decimal individual = Individual(settings, fees, p, teams);
        invoice.IndividualTotal += individual;
        decimal upfront = received(personKey(p), individual, personPaid(p));
        invoice.IndividualPaid += upfront;
        invoice.ParticipantPaid[p] = upfront;
      }
      foreach (var team in teams)
      {
        if (!fees.HasTeamFees || team.Members.Count == 0) continue;
        var rate = fees.TeamFee(team.ScoringId, team.TeamId);
        bool teamExempt = TeamExempt(settings, fees, team);
        if (teamExempt) rate = 0m;
        var owners = team.Members.GroupBy(ownerKey, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
        FeeInvoice target;
        if (grouping != FeeGrouping.Team && owners.Count > 1)
        {
          target = get("extra-team:" + teamKey(team),  "Mannschaft " + team.Label + " (mehrere " +
            (grouping == FeeGrouping.Club ? "Vereine" : "Verbände/Nationen") + ")");
          target.IsTeamOnly = true;
          target.IsTeamOnlyExempt = teamExempt;
          target.TeamMembers.AddRange(team.Members);
        }
        else if (grouping == FeeGrouping.Team)
          target = get("team:" + team.SelectionId, team.Label);
        else target = owner(owners[0]);
        string caption = team.ScoringName + " – " + team.Label + (teamExempt ? " (nenngeldbefreit)" : "");
        // Charge key is independent of the display name and scoring label.
        string uniqueCaption = caption;
        int suffix = 2;
        while (target.TeamPaidAmounts.ContainsKey(uniqueCaption)) uniqueCaption = caption + " (" + suffix++ + ")";
        target.TeamCharges.Add(new KeyValuePair<string, decimal>(uniqueCaption, rate));
        if (teamExempt) target.ExemptTeamCharges.Add(uniqueCaption);
        decimal upfront = received(teamKey(team), rate, settings.IsTeamPaid(team.ScoringId, team.SelectionId, rules));
        target.TeamPaid += upfront; target.TeamPaidAmounts[uniqueCaption] = upfront;
      }
      // A fixed deposit belongs to its configured organization, not the
      // report's grouping. If it spans several report groups, show it once
      // on a separate deposit statement; never split or double-charge it.
      if (fees.HasDeposit)
      {
        var liable = Liable(race, settings, fees, teams);
        var basis = DepositGrouping(fees, grouping);
        if (fees.DepositMode == DepositMode.PerBib)
        {
          foreach (var bib in liable.Where(p => p.StartNumber > 0).GroupBy(p => p.StartNumber))
          {
            var payer = bib.First();
            var target = owner(payer);
            decimal upfront = received(bibKey(bib), fees.DepositAmount, rules.PaidDeposit && bib.All(personPaid));
            target.ParticipantDeposit[payer] = fees.DepositAmount;
            target.ParticipantDepositPaid[payer] = upfront;
            target.Deposit += fees.DepositAmount;
            target.DepositPaid += upfront;
          }
        }
        else
        {
          foreach (var unit in liable.GroupBy(p => Label(p, basis), StringComparer.OrdinalIgnoreCase))
          {
            var owners = unit.GroupBy(ownerKey, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
            var target = owners.Count == 1 ? owner(owners[0]) :
              get("extra-deposit:" + depositKey(basis, unit.Key), "Kaution " + (basis == FeeGrouping.Club ? "Verein " : "Verband/Nation ") + unit.Key);
            if (owners.Count > 1) { target.IsDepositOnly = true; target.DepositMembers.AddRange(unit); }
            target.Deposit += fees.DepositAmount;
            target.DepositPaid += received(depositKey(basis, unit.Key), fees.DepositAmount, rules.PaidDeposit && unit.All(personPaid));
          }
        }
      }
      return groups.Values.OrderBy(g => g.Name == "(ohne Zuordnung)").ThenBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }
  }
}
