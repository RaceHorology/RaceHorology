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

using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaceHorologyLib;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace RaceHorologyLibTest
{
  [TestClass]
  [DeploymentItem(@"resources\FreeSans.ttf", @"resources")]
  [DeploymentItem(@"resources\FreeSansBold.ttf", @"resources")]
  [DeploymentItem(@"resources\FreeSansOblique.ttf", @"resources")]
  public class EntryFeeTests
  {
    public TestContext TestContext { get; set; }
    [TestMethod]
    [DeploymentItem(@"TestDataBases\TestDB_LessParticipants_MultipleRaces.mdb")]
    public void NativeAndRaceSpecificFeesPersist()
    {
      SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());
      var path = TestUtilities.CreateWorkingFileFrom(TestContext.TestDeploymentDir, "TestDB_LessParticipants_MultipleRaces.mdb");
      var db = new Database();
      db.Connect(path);
      var model = new AppDataModel(db);
      var settings = EntryFeeSettings.Load(model);
      Assert.IsTrue(model.GetRaces().Count >= 2);
      var r1 = model.GetRaces()[0].RaceType;
      var r2 = model.GetRaces()[1].RaceType;
      var cls = model.GetParticipantClasses().First().Id;
      settings.Global.IndividualEnabled = true;
      settings.Global.IndividualMode = IndividualFeeMode.Class;
      settings.Global.Classes[cls] = 9.25m;
      settings.Global.DepositMode = DepositMode.PerBib;
      settings.Global.DepositAmount = 10m;
      settings.Global.ExemptClubs.Add("Testverein");
      settings.Global.ExemptNations.Add("Testverband");
      settings.Global.ExemptTeams["wertung-2"] = new List<string> { "team-1" };
      settings.Global.TeamExemptionFeeOnly = true;
      settings.Global.PaidClubs.Add("Testverein bezahlt");
      settings.Global.PaidNations.Add("Testverband bezahlt");
      settings.Global.PaidTeams["wertung-2"] = new List<string> { "team-1" };
      settings.Global.PaidDeposit = true;
      settings.Global.TeamPaymentFeeOnly = true;
      var local = settings.Global.Copy();
      local.Classes[cls] = 12.50m;
      local.TeamExemptionFeeOnly = false;
      local.PaidClubs.Clear();
      local.PaidDeposit = false;
      local.TeamPaymentFeeOnly = false;
      settings.SetOverride(r2, local);
      settings.Save(model);
      model.Close();
      db = new Database();
      db.Connect(path);
      model = new AppDataModel(db);
      try
      {
        var loaded = EntryFeeSettings.Load(model);
        Assert.AreEqual(9.25m, db.ReadNativeEntryFees()[cls]);
        Assert.AreEqual(9.25m, loaded.ForRace(r1).ClassFee(cls));
        Assert.AreEqual(12.50m, loaded.ForRace(r2).ClassFee(cls));
        Assert.AreEqual(10m, loaded.ForRace(r1).DepositAmount);
        Assert.IsFalse(loaded.HasOverride(r1));
        Assert.IsTrue(loaded.HasOverride(r2));
        Assert.IsTrue(loaded.ForRace(r1).TeamExemptionFeeOnly);
        Assert.IsFalse(loaded.ForRace(r2).TeamExemptionFeeOnly);
        CollectionAssert.Contains(loaded.ForRace(r1).PaidClubs, "Testverein bezahlt");
        CollectionAssert.Contains(loaded.ForRace(r1).PaidNations, "Testverband bezahlt");
        Assert.IsTrue(loaded.IsTeamPaid("wertung-2", "team-1", loaded.ForRace(r1)));
        Assert.IsFalse(loaded.IsTeamPaid("wertung-3", "team-1", loaded.ForRace(r1)));
        Assert.IsTrue(loaded.ForRace(r1).PaidDeposit);
        Assert.IsTrue(loaded.ForRace(r1).TeamPaymentFeeOnly);
        Assert.AreEqual(0, loaded.ForRace(r2).PaidClubs.Count);
        Assert.IsFalse(loaded.ForRace(r2).PaidDeposit);
        Assert.IsFalse(loaded.ForRace(r2).TeamPaymentFeeOnly);
        loaded.Global.Classes[cls] = 11m;
        Assert.AreEqual(11m, loaded.ForRace(r1).ClassFee(cls));
        Assert.AreEqual(12.50m, loaded.ForRace(r2).ClassFee(cls));
        loaded.SetOverride(r2, null);
        Assert.AreEqual(11m, loaded.ForRace(r2).ClassFee(cls));
        Assert.IsTrue(loaded.IsExempt(" testverein "));
        CollectionAssert.Contains(loaded.Global.ExemptNations, "Testverband");
        Assert.IsTrue(loaded.IsTeamExempt("wertung-2", "team-1", loaded.Global));
        Assert.IsFalse(loaded.IsTeamExempt("wertung-3", "team-1", loaded.Global));
        using (var stream = new MemoryStream())
        {
          new EntryFeeReport(model.GetRaces()[0], true).Generate(stream);
          Assert.IsTrue(stream.ToArray().Length > 1000);
        }
      }
      finally { model.Close(); }
    }

    [TestMethod]
    [DeploymentItem(@"TestDataBases\TestDB_LessParticipants_MultipleRaces.mdb")]
    public void NativeProjectionRefreshesForNewClass()
    {
      SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());
      var path = TestUtilities.CreateWorkingFileFrom(TestContext.TestDeploymentDir, "TestDB_LessParticipants_MultipleRaces.mdb");
      var db = new Database(); db.Connect(path);
      var model = new AppDataModel(db);
      try
      {
        var settings = EntryFeeSettings.Load(model);
        settings.Global.IndividualEnabled = true;
        settings.Global.IndividualMode = IndividualFeeMode.Flat;
        settings.Global.DefaultAmount = 15m;
        settings.Save(model);
        Assert.IsFalse(EntryFeeSettings.Load(model).NeedsNativeProjection(model));
        var existing = model.GetParticipantClasses().First();
        var newClass = new ParticipantClass(null, existing.Group, "Nenngeld Testklasse", existing.Sex, existing.Year, 999);
        model.GetParticipantClasses().Add(newClass);
        var loaded = EntryFeeSettings.Load(model);
        Assert.IsTrue(loaded.NeedsNativeProjection(model));
        Assert.AreEqual(15m, loaded.Global.FeeForClass(newClass));
        loaded.Save(model);
        Assert.AreEqual(15m, db.ReadNativeEntryFees()[newClass.Id]);
        Assert.IsFalse(EntryFeeSettings.Load(model).NeedsNativeProjection(model));
      }
      finally { model.Close(); }
    }

    [TestMethod]
    [DeploymentItem(@"TestDataBases\TestDB_LessParticipants_MultipleRaces.mdb")]
    public void FeeExemptClubRemainsInReportWhenDepositIsPayable()
    {
      SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());
      var path = TestUtilities.CreateWorkingFileFrom(TestContext.TestDeploymentDir, "TestDB_LessParticipants_MultipleRaces.mdb");
      var db = new Database(); db.Connect(path);
      var model = new AppDataModel(db);
      try
      {
        var race = model.GetRaces().First();
        var people = race.GetParticipants().ToList();
        Assert.IsTrue(people.Count >= 2);
        foreach (var p in people) p.Participant.Club = "Zahlender Testverein";
        people[0].Participant.Club = "Befreiter Testverein";
        var settings = EntryFeeSettings.Load(model);
        var fees = settings.ForRace(race.RaceType);
        fees.IndividualEnabled = true;
        fees.IndividualMode = IndividualFeeMode.Flat;
        fees.DefaultAmount = 10m;
        fees.TeamEnabled = false;
        fees.ExemptClubs = new List<string> { "Befreiter Testverein" };
        fees.DepositMode = DepositMode.Fixed;
        fees.DepositAmount = 5m;
        fees.ExemptDeposit = false;
        settings.Save(model);

        string reportText(bool overview = true, bool control = true, bool sheets = true)
        {
          using (var stream = new MemoryStream())
          {
            new EntryFeeReport(race, true) {
              ShowExempt = false, ShowOverview = overview, ShowControlList = control, ShowIndividualSheets = sheets
            }.Generate(stream);
            using (var input = new MemoryStream(stream.ToArray()))
            using (var pdf = new iText.Kernel.Pdf.PdfDocument(new iText.Kernel.Pdf.PdfReader(input)))
              return string.Join("\n", Enumerable.Range(1, pdf.GetNumberOfPages()).Select(i =>
                iText.Kernel.Pdf.Canvas.Parser.PdfTextExtractor.GetTextFromPage(pdf.GetPage(i))));
          }
        }

        Assert.IsTrue(reportText().Contains("Befreiter Testverein"));
        fees.ExemptDeposit = true;
        settings.Save(model);
        Assert.IsFalse(reportText().Contains("Befreiter Testverein"));
        var summaryOnly = reportText(true, true, false);
        Assert.IsTrue(summaryOnly.Contains("Gesamtübersicht"));
        Assert.IsTrue(summaryOnly.Contains("Kautionsliste"));
        Assert.IsFalse(summaryOnly.Contains("Nenngeld gesamt:"));
        var onlyOverview = reportText(true, false, false);
        Assert.IsFalse(onlyOverview.Contains("Kautionsliste"));
        var onlyControl = reportText(false, true, false);
        Assert.IsFalse(onlyControl.Contains("Gesamtübersicht"));
        var onlySheets = reportText(false, false, true);
        Assert.IsTrue(onlySheets.Contains("Nenngeld gesamt:"));
        Assert.IsFalse(onlySheets.Contains("Gesamtübersicht"));
        Assert.ThrowsException<System.InvalidOperationException>(() => reportText(false, false, false));
      }
      finally { model.Close(); }
    }

    [TestMethod]
    [DeploymentItem(@"TestDataBases\TestDB_LessParticipants_MultipleRaces.mdb")]
    public void PaymentMarksKeepFeesAndTeamRegistrationsSeparate()
    {
      SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());
      var path = TestUtilities.CreateWorkingFileFrom(TestContext.TestDeploymentDir, "TestDB_LessParticipants_MultipleRaces.mdb");
      var db = new Database(); db.Connect(path);
      var model = new AppDataModel(db);
      try
      {
        var race = model.GetRaces().First();
        var people = race.GetParticipants().ToList();
        Assert.IsTrue(people.Count >= 2);
        foreach (var p in people)
        {
          p.Participant.Club = "Offen";
          p.Participant.Nation = "Verband A";
        }
        people[0].Participant.Club = "Vorab";
        var settings = new EntryFeeSettings { Global = new RaceEntryFees() };
        var fees = settings.Global;
        fees.IndividualEnabled = true;
        fees.DefaultAmount = 10m;
        fees.TeamEnabled = true;
        fees.TeamRates["a"] = 15m;
        fees.TeamRates["b"] = 20m;
        fees.DepositMode = DepositMode.Fixed;
        fees.DepositAmount = 5m;
        var teams = new[] {
          new TeamFeeRegistration { ScoringId = "a", ScoringName = "A", TeamId = "1", TeamName = "Mixed", Members = people.Take(2).ToList() },
          new TeamFeeRegistration { ScoringId = "b", ScoringName = "B", TeamId = "1", TeamName = "Mixed", Members = people.Take(2).ToList() }
        };
        List<FeeInvoice> calculate(FeeGrouping grouping) => EntryFeeCalculation.Calculate(race, settings, grouping, teams);
        var original = calculate(FeeGrouping.Club);
        fees.PaidClubs.Add(" vorab ");
        fees.PaidDeposit = true;
        var club = calculate(FeeGrouping.Club);
        Assert.AreEqual(original.Sum(g => g.Total), club.Sum(g => g.Total));
        Assert.AreEqual(original.Sum(g => g.Deposit), club.Sum(g => g.Deposit));
        Assert.AreEqual(10m, club.Sum(g => g.IndividualPaid));
        Assert.AreEqual(0m, club.Sum(g => g.TeamPaid));
        Assert.AreEqual(5m, club.Sum(g => g.DepositPaid));
        Assert.AreEqual(5m, calculate(FeeGrouping.Nation).Single().DepositPaid);
        Assert.AreEqual(10m, calculate(FeeGrouping.Nation).Sum(g => g.Deposit)); // Fixed per club, independent of report grouping.
        fees.PaidNations.Add("Verband A");
        var nation = calculate(FeeGrouping.Nation).Single();
        Assert.AreEqual(10m * people.Count, nation.IndividualPaid);
        Assert.AreEqual(0m, nation.TeamPaid);
        Assert.AreEqual(10m, nation.DepositPaid);
        fees.PaidNations.Clear();
        fees.PaidTeams["a"] = new List<string> { "1" };
        fees.TeamPaymentFeeOnly = true;
        var teamOnly = calculate(FeeGrouping.Club);
        Assert.AreEqual(10m, teamOnly.Sum(g => g.IndividualPaid));
        Assert.AreEqual(15m, teamOnly.Sum(g => g.TeamPaid));
        Assert.AreEqual(5m, teamOnly.Sum(g => g.DepositPaid));
        Assert.IsFalse(settings.IsTeamPaid("b", "1", fees));
        Assert.AreEqual(15m, teamOnly.Where(g => g.IsTeamOnly).Sum(g => g.TeamPaid));
        fees.TeamPaymentFeeOnly = false;
        Assert.AreEqual(20m, calculate(FeeGrouping.Club).Sum(g => g.IndividualPaid));
        Assert.AreEqual(15m, calculate(FeeGrouping.Club).Sum(g => g.TeamPaid));
        fees.DepositMode = DepositMode.PerBib;
        fees.PaidTeams.Clear();
        var byBib = calculate(FeeGrouping.Nation).Single();
        Assert.AreEqual(5m * people.Where(p => p.StartNumber > 0).GroupBy(p => p.StartNumber)
          .Count(g => g.All(p => p == people[0])), byBib.DepositPaid);
        fees.PaidDeposit = false;
        Assert.AreEqual(0m, calculate(FeeGrouping.Nation).Sum(g => g.DepositPaid));
        fees.ExemptClubs = new List<string> { "Vorab" };
        Assert.AreEqual(0m, calculate(FeeGrouping.Club).Sum(g => g.IndividualPaid));
      }
      finally { model.Close(); }
    }

    [TestMethod]
    [DeploymentItem(@"TestDataBases\TestDB_LessParticipants_MultipleRaces.mdb")]
    public void PaymentReportIsOptionalAndDoesNotConfirmAnOpenBalanceAsPrepaid()
    {
      SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());
      var path = TestUtilities.CreateWorkingFileFrom(TestContext.TestDeploymentDir, "TestDB_LessParticipants_MultipleRaces.mdb");
      var db = new Database(); db.Connect(path);
      var model = new AppDataModel(db);
      try
      {
        var race = model.GetRaces().First();
        var people = race.GetParticipants().ToList();
        Assert.IsTrue(people.Count >= 2);
        foreach (var p in people) p.Participant.Club = "Testverein B";
        people[0].Participant.Club = "Vorab";
        var settings = EntryFeeSettings.Load(model);
        var fees = settings.ForRace(race.RaceType);
        fees.IndividualEnabled = true;
        fees.IndividualMode = IndividualFeeMode.Flat;
        fees.DefaultAmount = 10m;
        fees.TeamEnabled = false;
        fees.DepositMode = DepositMode.Fixed;
        fees.DepositAmount = 5m;
        fees.PaidClubs.Add("Vorab");
        fees.PaidDeposit = true;
        settings.Save(model);
        string reportText(bool show)
        {
          using (var stream = new MemoryStream())
          {
            new EntryFeeReport(race, true) { ShowPaymentStatus = show }.Generate(stream);
            using (var input = new MemoryStream(stream.ToArray()))
            using (var pdf = new iText.Kernel.Pdf.PdfDocument(new iText.Kernel.Pdf.PdfReader(input)))
              return string.Join("\n", Enumerable.Range(1, pdf.GetNumberOfPages()).Select(i =>
                iText.Kernel.Pdf.Canvas.Parser.PdfTextExtractor.GetTextFromPage(pdf.GetPage(i))));
          }
        }
        var shown = reportText(true);
        Assert.AreEqual(2, System.Text.RegularExpressions.Regex.Matches(shown, @"\bOffen\b").Count);
        // The prepaid club has no outstanding individual fee or deposit;
        // the other club owes its full fee and fixed deposit.
        Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(shown,
          @"Vorab\s+1\s+10,00\s*€\s+0,00\s*€\s+5,00\s*€\s+0,00\s*€"));
        Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(shown,
          @"Testverein B\s+" + (people.Count - 1) + @"\s+" +
          System.Text.RegularExpressions.Regex.Escape(EntryFeeCalculation.Money(10m * (people.Count - 1)).Split(' ')[0]) +
          @"\s*€\s+" + System.Text.RegularExpressions.Regex.Escape(EntryFeeCalculation.Money(10m * (people.Count - 1)).Split(' ')[0]) +
          @"\s*€\s+5,00\s*€\s+5,00\s*€"));
        StringAssert.Contains(shown, "Einzelnenngeld vorab erhalten:");
        StringAssert.Contains(shown, "Startnummernkaution vorab erhalten:");
        StringAssert.Contains(shown, "Bei Startnummernausgabe noch zu entrichten:");
        Assert.IsFalse(reportText(false).Contains("vorab erhalten:"));
        Assert.IsFalse(reportText(false).Contains("Offen"));
        Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(reportText(false), @"\[\s*X\s*\]"));
      }
      finally { model.Close(); }
    }

    [TestMethod]
    [DeploymentItem(@"TestDataBases\TestDB_LessParticipants_MultipleRaces.mdb")]
    public void GlobalPaymentsFreezeAmountsAndLocalPaymentsDoNotFreezeTariffs()
    {
      SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());
      var path = TestUtilities.CreateWorkingFileFrom(TestContext.TestDeploymentDir, "TestDB_LessParticipants_MultipleRaces.mdb");
      var db = new Database(); db.Connect(path);
      var model = new AppDataModel(db);
      try
      {
        var race = model.GetRaces().First();
        var other = model.GetRaces().Skip(1).First();
        foreach (var p in model.GetParticipants()) p.Club = "Vorab";
        var participants = race.GetParticipants().ToList();
        Assert.IsTrue(participants.Count >= 2);
        var late = participants.Last().Participant;
        race.RemoveParticipant(late);
        int originalCount = race.GetParticipants().Count;
        int otherCount = other.GetParticipants().Count;
        var settings = EntryFeeSettings.Load(model);
        settings.Global.IndividualEnabled = true;
        settings.Global.IndividualMode = IndividualFeeMode.Flat;
        settings.Global.DefaultAmount = 12m;
        settings.Global.TeamEnabled = false;
        settings.Global.DepositMode = DepositMode.Fixed;
        settings.Global.DepositAmount = 5m;
        settings.UpdatePayments(model, null, new FeePaymentSelection { Clubs = new List<string> { "Vorab" }, Deposit = true });
        decimal paid(Race r) => EntryFeeCalculation.Calculate(r, settings, FeeGrouping.Club).Sum(g => g.IndividualPaid);
        Assert.AreEqual(originalCount * 12m, paid(race));
        Assert.AreEqual(otherCount * 12m, paid(other));
        race.AddParticipant(late, 999, 0);
        Assert.AreEqual(originalCount * 12m, paid(race));
        Assert.AreEqual(12m, EntryFeeCalculation.Calculate(race, settings, FeeGrouping.Club).Sum(g => g.IndividualTotal - g.IndividualPaid));
        settings.Global.DefaultAmount = 15m;
        settings.Global.DepositAmount = 7m;
        Assert.AreEqual(originalCount * 12m, paid(race));
        Assert.AreEqual(5m, EntryFeeCalculation.Calculate(race, settings, FeeGrouping.Club).Sum(g => g.DepositPaid));
        Assert.AreEqual(2m, EntryFeeCalculation.Calculate(race, settings, FeeGrouping.Club).Sum(g => g.Deposit - g.DepositPaid));

        settings.UpdatePayments(model, other, new FeePaymentSelection());
        Assert.IsTrue(settings.HasPaymentOverride(other.RaceType));
        Assert.IsFalse(settings.HasOverride(other.RaceType));
        Assert.AreEqual(0m, paid(other));
        Assert.AreEqual(otherCount * 15m, EntryFeeCalculation.Calculate(other, settings, FeeGrouping.Club).Sum(g => g.IndividualTotal));
        settings.Save(model);
        settings = EntryFeeSettings.Load(model);
        Assert.AreEqual(originalCount * 12m, paid(race));
        Assert.AreEqual(0m, paid(other));
        settings.ClearPaymentOverride(other.RaceType);
        Assert.AreEqual(otherCount * 12m, paid(other));
        settings.UpdatePayments(model, race, settings.PaymentForRace(race.RaceType), true);
        Assert.AreEqual((originalCount + 1) * 15m, paid(race));
        Assert.AreEqual(otherCount * 12m, paid(other));
      }
      finally { model.Close(); }
    }

    [TestMethod]
    [DeploymentItem(@"TestDataBases\TestDB_LessParticipants_MultipleRaces.mdb")]
    public void FixedDepositBasisIsIndependentOfReportGrouping()
    {
      SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());
      var path = TestUtilities.CreateWorkingFileFrom(TestContext.TestDeploymentDir, "TestDB_LessParticipants_MultipleRaces.mdb");
      var db = new Database(); db.Connect(path);
      var model = new AppDataModel(db);
      try
      {
        var race = model.GetRaces().First();
        var people = race.GetParticipants().ToList();
        Assert.IsTrue(people.Count >= 2);
        foreach (var p in people) { p.Participant.Club = "Ein Verein"; p.Participant.Nation = "A"; }
        people[0].Participant.Nation = "B";
        var settings = new EntryFeeSettings { Global = new RaceEntryFees { DepositMode = DepositMode.Fixed, DepositAmount = 10m } };
        settings.UpdatePayments(model, null, new FeePaymentSelection { Clubs = new List<string> { "Ein Verein" }, Deposit = true });
        var byNation = EntryFeeCalculation.Calculate(race, settings, FeeGrouping.Nation);
        Assert.AreEqual(1, byNation.Count(g => g.IsDepositOnly));
        Assert.AreEqual(10m, byNation.Sum(g => g.Deposit));
        Assert.AreEqual(10m, byNation.Sum(g => g.DepositPaid));
        Assert.AreEqual(10m, EntryFeeCalculation.Calculate(race, settings, FeeGrouping.Club).Sum(g => g.Deposit));
        settings.Global.DepositMode = DepositMode.FixedNation;
        Assert.AreEqual(20m, EntryFeeCalculation.Calculate(race, settings, FeeGrouping.Nation).Sum(g => g.Deposit));
        Assert.AreEqual(20m, EntryFeeCalculation.Calculate(race, settings, FeeGrouping.Club).Sum(g => g.Deposit));
        Assert.AreEqual(0m, EntryFeeCalculation.Calculate(race, settings, FeeGrouping.Club).Sum(g => g.DepositPaid));
        Assert.AreEqual(10m, EntryFeeCalculation.UnallocatedPayment(race, settings));
      }
      finally { model.Close(); }
    }

    [TestMethod]
    [DeploymentItem(@"TestDataBases\TestDB_LessParticipants_MultipleRaces.mdb")]
    public void SameNameTeamsHaveDistinctInvoicesAndSelections()
    {
      SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());
      var path = TestUtilities.CreateWorkingFileFrom(TestContext.TestDeploymentDir, "TestDB_LessParticipants_MultipleRaces.mdb");
      var db = new Database(); db.Connect(path);
      var model = new AppDataModel(db);
      try
      {
        var race = model.GetRaces().First();
        var people = race.GetParticipants().ToList();
        Assert.IsTrue(people.Count >= 2);
        foreach (var p in people) p.Participant.Team = null;
        var a = new Team(null, null, "Gleicher Name", 98);
        var b = new Team(null, null, "Gleicher Name", 99);
        model.GetTeams().Add(a); model.GetTeams().Add(b);
        people[0].Participant.Team = a; people[1].Participant.Team = b;
        var settings = new EntryFeeSettings { Global = new RaceEntryFees { TeamEnabled = true } };
        settings.Global.TeamRates[EntryFeeSettings.DefaultScoringId] = 5m;
        settings.UpdatePayments(model, null, new FeePaymentSelection {
          Teams = new Dictionary<string, List<string>> {
            [EntryFeeSettings.DefaultScoringId] = new List<string> { EntryFeeCalculation.TeamSelectionId(a) }
          }
        });
        var rows = EntryFeeCalculation.Calculate(race, settings, FeeGrouping.Team).Where(g => g.TeamTotal > 0m).ToList();
        Assert.AreEqual(2, rows.Count);
        Assert.AreEqual(2, rows.Select(g => g.Name).Distinct().Count());
        Assert.AreEqual(10m, rows.Sum(g => g.TeamTotal));
        Assert.AreEqual(5m, rows.Sum(g => g.TeamPaid));
      }
      finally { model.Close(); }
    }

    [TestMethod]
    [DeploymentItem(@"TestDataBases\TestDB_LessParticipants_MultipleRaces.mdb")]
    public void IndividualSheetRepeatsGroupNameOnContinuationPages()
    {
      SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());
      var path = TestUtilities.CreateWorkingFileFrom(TestContext.TestDeploymentDir, "TestDB_LessParticipants_MultipleRaces.mdb");
      var db = new Database(); db.Connect(path);
      var model = new AppDataModel(db);
      try
      {
        var race = model.GetRaces().First();
        const string club = "Fortsetzungsverein";
        foreach (var p in race.GetParticipants()) p.Participant.Club = club;
        for (int i = 0; i < 100; i++)
        {
          var p = new Participant { Name = "Teilnehmer " + i, Firstname = "Test", Year = 2010, Club = club };
          model.GetParticipants().Add(p);
          race.AddParticipant(p, (uint)(1000 + i));
        }
        using (var stream = new MemoryStream())
        {
          new EntryFeeReport(race, true) { ShowOverview = false, ShowControlList = false }.Generate(stream);
          using (var input = new MemoryStream(stream.ToArray()))
          using (var pdf = new iText.Kernel.Pdf.PdfDocument(new iText.Kernel.Pdf.PdfReader(input)))
          {
            Assert.IsTrue(pdf.GetNumberOfPages() > 1);
            for (int i = 1; i <= pdf.GetNumberOfPages(); i++)
              StringAssert.Contains(iText.Kernel.Pdf.Canvas.Parser.PdfTextExtractor.GetTextFromPage(pdf.GetPage(i)), club);
          }
        }
      }
      finally { model.Close(); }
    }

    [TestMethod]
    public void BatchedReceiptsPreserveLocalOverridesAndAllFeeKinds()
    {
      var sections=new FeeSections();
      const string race="Slalom";
      var edits=Enumerable.Range(1,180).Select(i=>new KeyValuePair<string,decimal?>("P:"+i,12m)).ToList();
      sections.SetReceipts(race,FeeKind.Individual,edits,true);
      sections.SetReceipt(race,FeeKind.Team,"T:1",5m,true,true);
      sections.SetReceipt(race,FeeKind.Deposit,"B:1",10m,true,true);
      Assert.AreEqual(2160m,sections.Receipts(race,FeeKind.Individual).Amounts.Values.Sum());
      Assert.AreEqual(12m,sections.ReceiptAmount(race,FeeKind.Individual,"P:1"));
      sections.SetReceipts(race,FeeKind.Individual,new[] {
        new KeyValuePair<string,decimal?>("P:1",null),
        new KeyValuePair<string,decimal?>("P:2",15m)
      },false);
      Assert.AreEqual(0m,sections.ReceiptAmount(race,FeeKind.Individual,"P:1"));
      Assert.AreEqual(12m,sections.ReceiptAmount(race,FeeKind.Individual,"P:1",true));
      Assert.AreEqual(15m,sections.ReceiptAmount(race,FeeKind.Individual,"P:2"));
      Assert.AreEqual(5m,sections.ReceiptAmount(race,FeeKind.Team,"T:1"));
      Assert.AreEqual(10m,sections.ReceiptAmount(race,FeeKind.Deposit,"B:1"));
      sections.SetReceipts(race,FeeKind.Individual,new[] {
        new KeyValuePair<string,decimal?>("P:1",12m),
        new KeyValuePair<string,decimal?>("P:2",12m)
      },false);
      Assert.AreEqual(0,sections.LocalReceipts[race].Count);
      sections.SetReceipt(race,FeeKind.Individual,"P:1",20m,true,true);
      Assert.AreEqual(20m,sections.ReceiptAmount(race,FeeKind.Individual,"P:1"));
      Assert.AreEqual(0m,sections.ReceiptAmount(race,FeeKind.Team,"P:1"));
    }

    [TestMethod]
    public void FeeTariffComparisonIgnoresOnlyExplicitDefaultRates()
    {
      var a=new RaceEntryFees{IndividualEnabled=true,DefaultAmount=12m,IndividualMode=IndividualFeeMode.Class};
      var b=a.Copy();
      b.Classes["1"]=12m;
      Assert.IsTrue(FeeSections.SameTariff(a,b,FeeKind.Individual));
      b.Classes["2"]=15m;
      Assert.IsFalse(FeeSections.SameTariff(a,b,FeeKind.Individual));
      a.Classes["2"]=15m;
      Assert.IsTrue(FeeSections.SameTariff(a,b,FeeKind.Individual));
      b.TeamRates["team"]=5m;
      Assert.IsTrue(FeeSections.SameTariff(a,b,FeeKind.Individual));
      Assert.IsFalse(FeeSections.SameTariff(a,b,FeeKind.Team));
    }

    [TestMethod]
    public void IndependentExemptionSelectionsKeepIndividualExceptions()
    {
      var rules=new FeeExemptionRules();
      var a=new FeeUnit { Key="P:a",Clubs=new List<string>{"A"},Nations=new List<string>{"N"} };
      var b=new FeeUnit { Key="P:b",Clubs=new List<string>{"A"},Nations=new List<string>{"N"} };
      rules.SetGroup(0,"A",new[]{a,b},true);
      Assert.IsTrue(rules.Matches(a)); Assert.IsTrue(rules.Matches(b));
      rules.SetUnit(b,false);
      Assert.IsTrue(rules.Matches(a)); Assert.IsFalse(rules.Matches(b));
      var late=new FeeUnit { Key="P:late",Clubs=new List<string>{"A"} };
      Assert.IsTrue(rules.Matches(late));
      rules.SetGroup(1,"N",new[]{a,b},true);
      Assert.IsTrue(rules.Matches(b));
      rules.SetGroup(0,"A",new[]{a,b,late},false);
      Assert.IsFalse(rules.Matches(a)); Assert.IsFalse(rules.Matches(b)); Assert.IsFalse(rules.Matches(late));
      Assert.IsTrue(rules.Copy().SameAs(rules));
    }

    [TestMethod]
    [DeploymentItem(@"TestDataBases\TestDB_LessParticipants_MultipleRaces.mdb")]
    public void IndependentSectionsInheritAndPreserveActualReceipts()
    {
      SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());
      var path=TestUtilities.CreateWorkingFileFrom(TestContext.TestDeploymentDir,"TestDB_LessParticipants_MultipleRaces.mdb");
      var db=new Database();db.Connect(path);var model=new AppDataModel(db);
      try
      {
        var race=model.GetRaces().First(); var other=model.GetRaces().Skip(1).First();
        var people=race.GetParticipants().ToList(); Assert.IsTrue(people.Count>=2);
        foreach(var p in model.GetParticipants()) { p.Club="A"; p.Nation="N"; }
        var settings=EntryFeeSettings.Load(model);
        settings.Global.IndividualEnabled=true;settings.Global.IndividualMode=IndividualFeeMode.Flat;settings.Global.DefaultAmount=12m;
        settings.Global.DepositMode=DepositMode.Fixed;settings.Global.DepositAmount=5m;
        FeeSections.Ensure(settings,model);
        var section=settings.Sections;
        var local=settings.ForRace(other.RaceType);
        local.DepositAmount=7m;section.SetTariff(settings,other.RaceType.ToString(),FeeKind.Deposit,local);
        settings.Global.DefaultAmount=15m;
        Assert.AreEqual(15m,settings.ForRace(other.RaceType).DefaultAmount);
        Assert.AreEqual(7m,settings.ForRace(other.RaceType).DepositAmount);
        var key=race.RaceType.ToString();
        var fees=settings.ForRace(race.RaceType);
        var units=FeeSections.Units(race,settings,fees,FeeKind.Individual,true);
        section.SetReceipt(key,FeeKind.Individual,units[0].Key,15m,true,true);
        var deposit=FeeSections.Units(race,settings,fees,FeeKind.Deposit,true).Single();
        section.SetReceipt(key,FeeKind.Deposit,deposit.Key,5m,true,true);
        var rule=section.Rules(null,FeeKind.Individual).Copy();
        var exempt=FeeUnit.ForPerson(people[1]);
        rule.SetUnit(exempt,true);section.SetRules(null,FeeKind.Individual,rule);
        var invoices=EntryFeeCalculation.Calculate(race,settings,FeeGrouping.Club);
        Assert.AreEqual(15m,invoices.Sum(g=>g.IndividualPaid));
        Assert.AreEqual((people.Count-1)*15m,invoices.Sum(g=>g.IndividualTotal));
        Assert.AreEqual(5m,invoices.Sum(g=>g.Deposit));
        Assert.AreEqual(5m,invoices.Sum(g=>g.DepositPaid));
        // A newly configured tariff cannot rewrite an old receipt.
        settings.Global.DefaultAmount=20m;
        Assert.AreEqual(15m,EntryFeeCalculation.Calculate(race,settings,FeeGrouping.Club).Sum(g=>g.IndividualPaid));
        section.SetReceipt(key,FeeKind.Individual,units[0].Key,0m,false,false);
        Assert.AreEqual(0m,EntryFeeCalculation.Calculate(race,settings,FeeGrouping.Club).Sum(g=>g.IndividualPaid));
        Assert.AreEqual(5m,EntryFeeCalculation.Calculate(race,settings,FeeGrouping.Club).Sum(g=>g.DepositPaid));
        section.ClearPayments(race.RaceType);
        Assert.AreEqual(15m,EntryFeeCalculation.Calculate(race,settings,FeeGrouping.Club).Sum(g=>g.IndividualPaid));
        section.Reviewed[key]=FeeSections.ReviewRows(race,settings);
        var removed=people.Last().Participant;
        race.RemoveParticipant(removed);
        Assert.IsTrue(section.Changes(race,settings).Count>0);
        race.AddParticipant(removed,999,0);
        settings.Save(model);
        settings=EntryFeeSettings.Load(model);
        Assert.IsNotNull(settings.Sections);
        Assert.AreEqual(20m,settings.ForRace(other.RaceType).DefaultAmount);
        Assert.AreEqual(7m,settings.ForRace(other.RaceType).DepositAmount);
        Assert.AreEqual(15m,EntryFeeCalculation.Calculate(race,settings,FeeGrouping.Nation).Sum(g=>g.IndividualPaid));
        Assert.AreEqual(5m,EntryFeeCalculation.Calculate(race,settings,FeeGrouping.Nation).Sum(g=>g.DepositPaid));
      }
      finally { model.Close(); }
    }

    [TestMethod]
    [DeploymentItem(@"TestDataBases\TestDB_LessParticipants_MultipleRaces.mdb")]
    public void MigrationPreservesLegacyAmountsAndIndependentExemptions()
    {
      SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());
      var path=TestUtilities.CreateWorkingFileFrom(TestContext.TestDeploymentDir,"TestDB_LessParticipants_MultipleRaces.mdb");
      var db=new Database();db.Connect(path);var model=new AppDataModel(db);
      try
      {
        var race=model.GetRaces().First();var people=race.GetParticipants().ToList();Assert.IsTrue(people.Count>=2);
        foreach(var p in people) p.Participant.Club="Zahlung";
        people[0].Participant.Club="Befreit";
        var settings=EntryFeeSettings.Load(model);
        settings.Global.IndividualEnabled=true;settings.Global.DefaultAmount=10m;settings.Global.IndividualMode=IndividualFeeMode.Flat;
        settings.Global.DepositMode=DepositMode.Fixed;settings.Global.DepositAmount=5m;
        settings.Global.ExemptClubs=new List<string>{"Befreit"};settings.Global.ExemptDeposit=false;
        settings.UpdatePayments(model,null,new FeePaymentSelection { Clubs=new List<string>{"Zahlung"},Deposit=true });
        var before=EntryFeeCalculation.Calculate(race,settings,FeeGrouping.Club);
        FeeSections.Ensure(settings,model);
        var after=EntryFeeCalculation.Calculate(race,settings,FeeGrouping.Club);
        var teams=EntryFeeCalculation.Registrations(race);
        var indexed=FeeUnit.ForRoster(race,teams);
        foreach (var person in race.GetParticipants())
        {
          var original=FeeUnit.ForPerson(person,teams);
          Assert.AreEqual(original.Key,indexed[person].Key);
          CollectionAssert.AreEquivalent(original.Teams,indexed[person].Teams);
        }
        var migratedFees=settings.ForRace(race.RaceType);
        Assert.AreEqual(after.Sum(g=>g.IndividualTotal),FeeSections.Units(race,settings,migratedFees,FeeKind.Individual,true).Sum(u=>u.Due));
        Assert.AreEqual(after.Sum(g=>g.Deposit),FeeSections.Units(race,settings,migratedFees,FeeKind.Deposit,true).Sum(u=>u.Due));
        Assert.AreEqual(before.Sum(g=>g.Total),after.Sum(g=>g.Total));
        Assert.AreEqual(before.Sum(g=>g.IndividualPaid),after.Sum(g=>g.IndividualPaid));
        Assert.AreEqual(before.Sum(g=>g.Deposit),after.Sum(g=>g.Deposit));
        Assert.AreEqual(before.Sum(g=>g.DepositPaid),after.Sum(g=>g.DepositPaid));
        Assert.AreEqual(5m,after.Single(g=>g.Name=="Befreit").Deposit);
        var rr=settings.Sections.Rules(null,FeeKind.Deposit).Copy();
        var exemptDepositUnit=FeeSections.Units(race,settings,settings.ForRace(race.RaceType),FeeKind.Deposit,false).Single(x=>x.Caption=="Befreit");
        rr.SetUnit(exemptDepositUnit,true);settings.Sections.SetRules(null,FeeKind.Deposit,rr);
        Assert.AreEqual(0m,EntryFeeCalculation.Calculate(race,settings,FeeGrouping.Club).Single(g=>g.Name=="Befreit").Deposit);
      }
      finally { model.Close(); }
    }

    [TestMethod]
    [DeploymentItem(@"TestDataBases\TestDB_LessParticipants_MultipleRaces.mdb")]
    public void FeeChangeNotificationSeesCommittedRaceTariffAndPreservesExemptReceipt()
    {
      SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());
      var path=TestUtilities.CreateWorkingFileFrom(TestContext.TestDeploymentDir,"TestDB_LessParticipants_MultipleRaces.mdb");
      var db=new Database(); db.Connect(path); var model=new AppDataModel(db);
      try
      {
        var race=model.GetRaces().First(); var other=model.GetRaces().Skip(1).First();
        var settings=EntryFeeSettings.Load(model);
        settings.Global.IndividualEnabled=true; settings.Global.IndividualMode=IndividualFeeMode.Flat;
        settings.Global.DefaultAmount=12m; settings.Global.TeamEnabled=false;
        settings.Global.DepositMode=DepositMode.None;
        FeeSections.Ensure(settings,model);
        var key=race.RaceType.ToString();
        var unit=FeeSections.Units(race,settings,settings.ForRace(race.RaceType),FeeKind.Individual,true).First();
        settings.Sections.SetReceipt(key,FeeKind.Individual,unit.Key,12m,true,true);
        settings.Save(model);
        var local=settings.ForRace(race.RaceType); local.DefaultAmount=17.42m;
        settings.Sections.SetTariff(settings,key,FeeKind.Individual,local);
        var rules=settings.Sections.Rules(key,FeeKind.Individual).Copy();
        rules.SetUnit(unit,true);settings.Sections.SetRules(key,FeeKind.Individual,rules);
        int notifications=0;
        EntryFeeSettings committed=null;
        model.EntryFeesChanged+=(sender,args)=>{notifications++; committed=EntryFeeSettings.Load(model);};
        settings.Save(model);
        Assert.AreEqual(1,notifications);
        Assert.IsNotNull(committed);
        Assert.AreEqual(17.42m,committed.ForRace(race.RaceType).DefaultAmount);
        Assert.AreEqual(12m,committed.ForRace(other.RaceType).DefaultAmount);
        Assert.AreEqual(0m,FeeSections.Units(race,committed,committed.ForRace(race.RaceType),FeeKind.Individual,true).Single(u=>u.Key==unit.Key).Due);
        Assert.AreEqual(12m,committed.Sections.ReceiptAmount(key,FeeKind.Individual,unit.Key));
        Assert.AreEqual(12m,EntryFeeCalculation.UnallocatedPayment(race,committed));
        using(var stream=new MemoryStream())
        {
          new EntryFeeReport(race,true) { ShowPaymentStatus=true }.Generate(stream);
          using(var input=new MemoryStream(stream.ToArray()))
          using(var pdf=new iText.Kernel.Pdf.PdfDocument(new iText.Kernel.Pdf.PdfReader(input)))
          {
            var report=string.Join("\n",Enumerable.Range(1,pdf.GetNumberOfPages()).Select(n=>
              iText.Kernel.Pdf.Canvas.Parser.PdfTextExtractor.GetTextFromPage(pdf.GetPage(n))));
            StringAssert.Contains(report,"17,42");
            StringAssert.Contains(report,"Nicht verrechnete Vorauszahlungen:");
          }
        }
      }
      finally { model.Close(); }
    }

    [TestMethod]
    [DeploymentItem(@"TestDataBases\TestDB_LessParticipants_MultipleRaces.mdb")]
    public void ReviewNamesChangedFieldsFromExistingSnapshots()
    {
      SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());
      var path=TestUtilities.CreateWorkingFileFrom(TestContext.TestDeploymentDir,"TestDB_LessParticipants_MultipleRaces.mdb");
      var db=new Database(); db.Connect(path); var model=new AppDataModel(db);
      try
      {
        var race=model.GetRaces().First();
        var person=race.GetParticipants().First();
        person.Participant.Club="Alter Verein"; person.Participant.Nation="ALT";
        person.StartNumber=101;
        var settings=EntryFeeSettings.Load(model);
        settings.Global.DepositMode=DepositMode.PerBib;settings.Global.DepositAmount=5m;
        FeeSections.Ensure(settings,model);
        settings.Sections.Reviewed[race.RaceType.ToString()]=FeeSections.ReviewRows(race,settings);
        person.Participant.Club="Neuer Verein"; person.Participant.Nation="NEU";
        person.StartNumber=125;
        string changes=string.Join("\n",settings.Sections.Changes(race,settings));
        StringAssert.Contains(changes,"Verein: Alter Verein → Neuer Verein");
        StringAssert.Contains(changes,"Verband/Nation: ALT → NEU");
        StringAssert.Contains(changes,"Startnummer (Kaution): 101 → 125");
        settings.Sections.Reviewed[race.RaceType.ToString()]=FeeSections.ReviewRows(race,settings);
        uint previousYear=person.Year;
        person.Participant.Year=previousYear+1;
        string identityChanges=string.Join("\n",settings.Sections.Changes(race,settings));
        StringAssert.Contains(identityChanges,"Jahrgang: "+previousYear+" → "+(previousYear+1));
        StringAssert.Contains(identityChanges,"bisherige Teilnehmeridentität");
      }
      finally { model.Close(); }
    }

    [TestMethod]
    [DeploymentItem(@"TestDataBases\TestDB_LessParticipants_MultipleRaces.mdb")]
    public void DeliberateFeeChangesDoNotAcknowledgeExternalRosterChanges()
    {
      SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());
      var path=TestUtilities.CreateWorkingFileFrom(TestContext.TestDeploymentDir,"TestDB_LessParticipants_MultipleRaces.mdb");
      var db=new Database(); db.Connect(path); var model=new AppDataModel(db);
      try
      {
        var race=model.GetRaces().First(); var person=race.GetParticipants().First();
        person.Participant.Club="Alter Verein";person.StartNumber=101;
        var settings=EntryFeeSettings.Load(model);
        settings.Global.IndividualEnabled=true;settings.Global.IndividualMode=IndividualFeeMode.Flat;
        settings.Global.DefaultAmount=10m;settings.Global.DepositMode=DepositMode.None;
        FeeSections.Ensure(settings,model);
        var section=settings.Sections;string key=race.RaceType.ToString();
        var unit=FeeUnit.ForPerson(person);
        section.SetReceipt(key,FeeKind.Individual,unit.Key,10m,true,true);
        section.Reviewed[key]=FeeSections.ReviewRows(race,settings);
        var beforeEdit=FeeSections.ReviewRows(race,settings);
        var local=settings.ForRace(race.RaceType);
        local.DefaultAmount=12m;local.DepositMode=DepositMode.PerBib;local.DepositAmount=5m;
        section.SetTariff(settings,key,FeeKind.Individual,local);
        section.SetTariff(settings,key,FeeKind.Deposit,local);
        Assert.AreEqual(0,section.Changes(race,settings,beforeEdit).Count);
        section.RebaseReview(race,settings,beforeEdit,false);
        Assert.AreEqual(0,section.Changes(race,settings).Count);
        Assert.AreEqual(10m,section.ReceiptAmount(key,FeeKind.Individual,unit.Key));

        // External club change must survive an unrelated fee edit and save.
        person.Participant.Club="Neuer Verein";
        beforeEdit=FeeSections.ReviewRows(race,settings);
        StringAssert.Contains(string.Join("\n",section.Changes(race,settings,beforeEdit)),"Verein: Alter Verein → Neuer Verein");
        local=settings.ForRace(race.RaceType);local.DefaultAmount=15m;local.DepositMode=DepositMode.None;
        section.SetTariff(settings,key,FeeKind.Individual,local);
        section.SetTariff(settings,key,FeeKind.Deposit,local);
        section.RebaseReview(race,settings,beforeEdit,false);
        var remaining=section.Changes(race,settings);
        Assert.AreEqual(1,remaining.Count);
        StringAssert.Contains(remaining[0],"Verein: Alter Verein → Neuer Verein");
        Assert.IsFalse(remaining[0].Contains("Startnummer (Kaution)"));
        settings.Save(model);
        settings=EntryFeeSettings.Load(model);section=settings.Sections;
        StringAssert.Contains(string.Join("\n",section.Changes(race,settings)),"Verein: Alter Verein → Neuer Verein");
        section.RebaseReview(race,settings,FeeSections.ReviewRows(race,settings),true);
        Assert.AreEqual(0,section.Changes(race,settings).Count);
        Assert.AreEqual(10m,section.ReceiptAmount(key,FeeKind.Individual,unit.Key));
      }
      finally { model.Close(); }
    }

    [TestMethod]
    [DeploymentItem(@"TestDataBases\TestDB_LessParticipants_MultipleRaces.mdb")]
    public void PerBibDetailsMatchInvoiceAmountsAndExemptionCounts()
    {
      SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());
      var path=TestUtilities.CreateWorkingFileFrom(TestContext.TestDeploymentDir,"TestDB_LessParticipants_MultipleRaces.mdb");
      var db=new Database(); db.Connect(path); var model=new AppDataModel(db);
      try
      {
        var race=model.GetRaces().First();
        var people=race.GetParticipants().ToList();
        Assert.IsTrue(people.Count>=2);
        for(int i=0;i<people.Count;i++)
        {
          people[i].Participant.Club="Testverein";
          people[i].Participant.Nation="Testverband";
          people[i].StartNumber=(uint)(100+i);
        }
        if(people.Count>=3) people[2].StartNumber=people[1].StartNumber;
        if(people.Count>=4) people[3].StartNumber=0;
        var settings=EntryFeeSettings.Load(model);
        settings.Global.IndividualEnabled=true; settings.Global.IndividualMode=IndividualFeeMode.Flat;
        settings.Global.DefaultAmount=10m; settings.Global.TeamEnabled=false;
        settings.Global.DepositMode=DepositMode.PerBib;settings.Global.DepositAmount=5m;
        FeeSections.Ensure(settings,model);
        var exempt=FeeUnit.ForPerson(people[0]);
        foreach(var kind in new[]{FeeKind.Individual,FeeKind.Deposit})
        {
          var rule=settings.Sections.Rules(null,kind).Copy();
          rule.SetUnit(exempt,true);settings.Sections.SetRules(null,kind,rule);
        }
        var activeFees=settings.ForRace(race.RaceType);
        var bibUnit=FeeSections.Units(race,settings,activeFees,FeeKind.Deposit,true).First(x=>x.Due>0m);
        settings.Sections.SetReceipt(race.RaceType.ToString(),FeeKind.Deposit,bibUnit.Key,2m,true,true);
        decimal expected=5m*people.Skip(1).Where(p=>p.StartNumber>0).Select(p=>p.StartNumber).Distinct().Count();
        foreach(var grouping in new[]{FeeGrouping.Club,FeeGrouping.Nation,FeeGrouping.Team})
        {
          var invoices=EntryFeeCalculation.Calculate(race,settings,grouping);
          Assert.AreEqual(expected,invoices.Sum(g=>g.Deposit));
          Assert.AreEqual(2m,invoices.Sum(g=>g.DepositPaid));
          foreach(var invoice in invoices)
          {
            Assert.AreEqual(invoice.Deposit,invoice.ParticipantDeposit.Values.Sum());
            Assert.AreEqual(invoice.DepositPaid,invoice.ParticipantDepositPaid.Values.Sum());
            Assert.IsFalse(invoice.ParticipantDeposit.ContainsKey(people[0]));
            Assert.IsTrue(invoice.ParticipantDeposit.Keys.All(p=>p.StartNumber>0));
          }
        }
        settings.Save(model);
        string rendered(bool showDeposit, bool overview = false, bool control = false, bool sheets = true, FeeGrouping grouping = FeeGrouping.Club)
        {
          using(var output=new MemoryStream())
          {
            new EntryFeeReport(race,true) { Grouping=grouping, ShowOverview=overview,
              ShowControlList=control, ShowIndividualSheets=sheets, ShowDeposit=showDeposit, ShowPaymentStatus=true }.Generate(output);
            using(var input=new MemoryStream(output.ToArray()))
            using(var pdf=new iText.Kernel.Pdf.PdfDocument(new iText.Kernel.Pdf.PdfReader(input)))
              return System.Text.RegularExpressions.Regex.Replace(string.Join(" ",Enumerable.Range(1,pdf.GetNumberOfPages()).Select(n=>
                iText.Kernel.Pdf.Canvas.Parser.PdfTextExtractor.GetTextFromPage(pdf.GetPage(n)))) ,@"\s+"," ");
          }
        }
        var report=rendered(true);
        StringAssert.Contains(report,"1 von "+people.Count+" Teilnehmern ist nenngeldbefreit.");
        StringAssert.Contains(report,"1 von "+people.Count+" Teilnehmern ist kautionsbefreit.");
        StringAssert.Contains(report,"Startnummernkaution vorab erhalten:");
        StringAssert.Contains(report,"(Kaution vorab erhalten:");
        Assert.IsFalse(report.Contains("(kautionsbefreit)"));
        Assert.IsFalse(rendered(true, grouping: FeeGrouping.Nation).Contains("(nenngeldbefreit)"));
        Assert.IsFalse(rendered(true, grouping: FeeGrouping.Nation).Contains("(kautionsbefreit)"));
        Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(report,@"Klasse\s+Nenngeld\s+Kaution"));
        if(people.Count>=3) StringAssert.Contains(report,"mehrfach zugeordnete Startnummer");
        if(people.Count>=4) StringAssert.Contains(report,"Noch keine Startnummer zugewiesen.");
        Assert.IsFalse(rendered(false).Contains("Startnummernkaution:"));
        Assert.IsFalse(rendered(false).Contains("kautionsbefreit"));
        foreach (var compact in new[] { rendered(true, true, false, false), rendered(true, false, true, false) })
        {
          StringAssert.Contains(compact, "(1 von " + people.Count + " nenngeldbefreit;");
          StringAssert.Contains(compact, "1 von " + people.Count + " kautionsbefreit)");
          Assert.IsFalse(compact.Contains("1 von " + people.Count + " Teilnehmern"));
        }
        // Full exemptions have no redundant count and use collective sentences.
        foreach (var kind in new[] { FeeKind.Individual, FeeKind.Deposit })
        {
          var rule = settings.Sections.Rules(null, kind).Copy();
          foreach (var person in people) rule.SetUnit(FeeUnit.ForPerson(person), true);
          settings.Sections.SetRules(null, kind, rule);
        }
        settings.Save(model);
        foreach (var compact in new[] { rendered(true, true, false, false), rendered(true, false, true, false) })
        {
          StringAssert.Contains(compact, "(nenngeldbefreit; kautionsbefreit)");
          Assert.IsFalse(compact.Contains(people.Count + " von " + people.Count));
        }
        var fullyExempt = rendered(true);
        StringAssert.Contains(fullyExempt, "Die Teilnehmer des Vereins sind nenngeldbefreit.");
        StringAssert.Contains(fullyExempt, "Die Teilnehmer des Vereins sind kautionsbefreit.");
        // A mixed registration uses a separate note under the group name,
        // and a waived team is described below its charge table.
        foreach (var person in people) person.Participant.Team = null;
        people[0].Participant.Club = "Anderer Verein";
        var mixedTeam = new Team(null, null, "Testmannschaft", 99);
        model.GetTeams().Add(mixedTeam);
        people[0].Participant.Team = mixedTeam;
        people[1].Participant.Team = mixedTeam;
        var teamTariff = settings.ForRace(race.RaceType);
        teamTariff.TeamEnabled = true;
        teamTariff.TeamRates[EntryFeeSettings.DefaultScoringId] = 5m;
        settings.Sections.SetTariff(settings, null, FeeKind.Team, teamTariff);
        var registration = EntryFeeCalculation.Registrations(race).Single();
        var teamRule = settings.Sections.Rules(null, FeeKind.Team).Copy();
        teamRule.SetUnit(FeeUnit.ForTeam(registration), true);
        settings.Sections.SetRules(null, FeeKind.Team, teamRule);
        settings.Save(model);
        var mixedOverview = rendered(true, true, false, false);
        StringAssert.Contains(mixedOverview, "Mannschaft Testmannschaft");
        StringAssert.Contains(mixedOverview, "(mehrere Vereine)");
        var mixedSheets = rendered(true);
        StringAssert.Contains(mixedSheets, "Die Mannschaft ist vom Mannschaftsnenngeld befreit.");
        Assert.IsFalse(mixedSheets.Contains("(nenngeldbefreit)"));
        Assert.IsFalse(mixedSheets.Contains("(kautionsbefreit)"));
      }
      finally { model.Close(); }
    }

    [TestMethod]
    [DeploymentItem(@"TestDataBases\TestDB_Empty.mdb")]
    public void DeletedTeamIdIsNotReusedAcrossDatabaseReopen()
    {
      var path = TestUtilities.CreateWorkingFileFrom(TestContext.TestDeploymentDir, "TestDB_Empty.mdb");
      var db = new Database(); db.Connect(path);
      var previous = new Team(null, null, "Identischer Name", 99);
      db.CreateOrUpdateTeam(previous);
      var id = uint.Parse(previous.Id);
      string selection = EntryFeeCalculation.TeamSelectionId(previous);
      db.RemoveTeam(previous);
      db.Close();
      db = new Database(); db.Connect(path);
      try
      {
        var replacement = new Team(null, null, "Identischer Name", 99);
        db.CreateOrUpdateTeam(replacement);
        Assert.IsTrue(uint.Parse(replacement.Id) > id);
        Assert.AreNotEqual(selection, EntryFeeCalculation.TeamSelectionId(replacement));
      }
      finally { db.Close(); }
    }

    [TestMethod]
    [DeploymentItem(@"TestDataBases\TestDB_LessParticipants_MultipleRaces.mdb")]
    public void CalculationUsesRegistrationsAndSeparateTeamCharges()
    {
      SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());
      var path = TestUtilities.CreateWorkingFileFrom(TestContext.TestDeploymentDir, "TestDB_LessParticipants_MultipleRaces.mdb");
      var db = new Database(); db.Connect(path);
      var model = new AppDataModel(db);
      try
      {
        var race = model.GetRaces().First();
        var people = race.GetParticipants().ToList();
        Assert.IsTrue(people.Count >= 2);
        foreach (var p in people) p.Participant.Club = "Zahlender Verein";
        people[0].Participant.Club = "Befreit";
        var settings = new EntryFeeSettings { Global = new RaceEntryFees() };
        settings.ExemptClubs.Add("Befreit");
        var fees = settings.ForRace(race.RaceType);
        fees.IndividualEnabled = true;
        fees.DefaultAmount = 12m;
        fees.TeamEnabled = true;
        fees.DepositMode = DepositMode.PerBib;
        fees.DepositAmount = 10m;
        fees.ExemptDeposit = true;
        fees.TeamRates["a"] = 15m;
        fees.TeamRates["b"] = 20m;
        var teams = new[] {
          new TeamFeeRegistration { ScoringId = "a", ScoringName = "A", TeamId = "1", TeamName = "Team", Members = people.Skip(1).ToList() },
          new TeamFeeRegistration { ScoringId = "b", ScoringName = "B", TeamId = "1", TeamName = "Team", Members = people.Skip(1).ToList() }
        };
        var groups = EntryFeeCalculation.Calculate(race, settings, FeeGrouping.Club, teams);
        Assert.AreEqual(people.Count, groups.Sum(g => g.Participants.Count));
        Assert.AreEqual(12m * (people.Count - 1), groups.Sum(g => g.IndividualTotal));
        Assert.AreEqual(35m, groups.Sum(g => g.TeamTotal));
        Assert.AreEqual(0m, groups.Single(g => g.Name == "Befreit").Deposit);
        Assert.AreEqual(10m * people.Skip(1).Where(p => p.StartNumber > 0).Select(p => p.StartNumber).Distinct().Count(), groups.Sum(g => g.Deposit));
        // A selected team waives its own fee and the members' individual fees.
        // Another scoring with the same team ID must not be waived automatically.
        fees.ExemptTeams["a"] = new List<string> { "1" };
        Assert.IsTrue(settings.IsTeamExempt("a", "1", fees));
        Assert.IsFalse(settings.IsTeamExempt("b", "1", fees));
        var waived = EntryFeeCalculation.Calculate(race, settings, FeeGrouping.Club, teams);
        Assert.AreEqual(0m, waived.Sum(g => g.IndividualTotal));
        Assert.AreEqual(20m, waived.Sum(g => g.TeamTotal));
        Assert.AreEqual(0m, waived.Sum(g => g.Deposit));
        fees.TeamExemptionFeeOnly = true;
        var teamFeeOnly = EntryFeeCalculation.Calculate(race, settings, FeeGrouping.Club, teams);
        Assert.AreEqual(12m * (people.Count - 1), teamFeeOnly.Sum(g => g.IndividualTotal));
        Assert.AreEqual(20m, teamFeeOnly.Sum(g => g.TeamTotal));
        Assert.AreEqual(0m, teamFeeOnly.Single(g => g.Name == "Befreit").Deposit);
        Assert.AreEqual(10m * people.Skip(1).Where(p => p.StartNumber > 0).Select(p => p.StartNumber).Distinct().Count(),
          teamFeeOnly.Sum(g => g.Deposit));
        fees.TeamExemptionFeeOnly = false;
        fees.ExemptDeposit = false;
        Assert.AreEqual(10m * people.Where(p => p.StartNumber > 0).Select(p => p.StartNumber).Distinct().Count(),
          EntryFeeCalculation.Calculate(race, settings, FeeGrouping.Club, teams).Sum(g => g.Deposit));
        fees.ExemptDeposit = true;
        fees.ExemptTeams.Clear();
        fees.DepositMode = DepositMode.Fixed;
        Assert.AreEqual(10m, EntryFeeCalculation.Calculate(race, settings, FeeGrouping.Club, teams).Sum(g => g.Deposit));
        fees.IndividualMode = IndividualFeeMode.Group;
        var member = people.Skip(1).First();
        if (member.Group != null)
        {
          fees.GroupRates[member.Group.Id] = 7m;
          Assert.AreEqual(7m, EntryFeeCalculation.Individual(settings, fees, member));
        }
        fees.IndividualMode = IndividualFeeMode.Category;
        if (member.Sex != null)
        {
          fees.CategoryRates[member.Sex.Name.ToString()] = 8m;
          Assert.AreEqual(8m, EntryFeeCalculation.Individual(settings, fees, member));
        }
        // Mixed teams pay the team fee only once; the individual fees and bibs stay with their owners.
        var mixed = new[] { new TeamFeeRegistration { ScoringId = "a", ScoringName = "A", TeamId = "mixed", TeamName = "Mixed", Members = people.Take(2).ToList() } };
        var split = EntryFeeCalculation.Calculate(race, settings, FeeGrouping.Club, mixed);
        Assert.AreEqual(people.Count, split.Sum(g => g.Participants.Count));
        var extra = split.Single(g => g.IsTeamOnly);
        Assert.AreEqual(15m, extra.TeamTotal);
        Assert.AreEqual(0m, extra.Deposit);
        Assert.AreEqual(2, extra.TeamMembers.Count);
        fees.ExemptTeams["a"] = new List<string> { "mixed" };
        fees.TeamExemptionFeeOnly = true;
        var mixedWaived = EntryFeeCalculation.Calculate(race, settings, FeeGrouping.Club, mixed);
        Assert.AreEqual(split.Sum(g => g.IndividualTotal), mixedWaived.Sum(g => g.IndividualTotal));
        Assert.AreEqual(split.Sum(g => g.Deposit), mixedWaived.Sum(g => g.Deposit));
        Assert.AreEqual(0m, mixedWaived.Sum(g => g.TeamTotal));
        Assert.IsTrue(mixedWaived.Single(g => g.IsTeamOnly).IsTeamOnlyExempt);
        fees.ExemptTeams.Clear();
        fees.TeamExemptionFeeOnly = false;
        people[1].Participant.Nation = "Verband A";
        fees.ExemptNations.Add(" verband a ");
        Assert.IsTrue(settings.IsParticipantExempt(people[1], fees));
        Assert.AreEqual(0m, EntryFeeCalculation.Individual(settings, fees, people[1]));
        Assert.AreEqual(0m, EntryFeeCalculation.Calculate(race, settings, FeeGrouping.Club, mixed).Sum(g => g.TeamTotal));
        fees.IndividualEnabled = false;
        fees.TeamEnabled = false;
        Assert.AreEqual(0m, EntryFeeCalculation.Calculate(race, settings, FeeGrouping.Club, teams).Sum(g => g.Total));
      }
      finally { model.Close(); }
    }
  }
}
