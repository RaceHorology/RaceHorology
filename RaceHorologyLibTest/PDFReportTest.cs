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
using System.Threading;
using System.Text;
using System.Linq;
using System.ComponentModel;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaceHorologyLib;
using iText.Kernel.Utils;
using iText.Kernel.Pdf;
using iText.Layout;
using iText.Layout.Element;

namespace RaceHorologyLibTest
{
  /// <summary>
  /// Summary description for PDFReportTest
  /// </summary>
  [TestClass]
  public class PDFReportTest
  {
    public PDFReportTest()
    {
      //
      // TODO: Add constructor logic here
      //

      System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
    }

    private SynchronizationContext previousSynchronizationContext;

    [TestInitialize]
    public void InitializeSynchronizationContext()
    {
      // Result position updates schedule the removal of the JustModified flag.
      // The console test runner does not supply the WPF synchronization context.
      previousSynchronizationContext = SynchronizationContext.Current;
      SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());
    }

    [TestCleanup]
    public void RestoreSynchronizationContext()
    {
      SynchronizationContext.SetSynchronizationContext(previousSynchronizationContext);
    }

    private TestContext testContextInstance;

    /// <summary>
    ///Gets or sets the test context which provides
    ///information about and functionality for the current test run.
    ///</summary>
    public TestContext TestContext
    {
      get
      {
        return testContextInstance;
      }
      set
      {
        testContextInstance = value;
      }
    }

    #region Additional test attributes
    //
    // You can use the following additional attributes as you write your tests:
    //
    // Use ClassInitialize to run code before running the first test in the class
    // [ClassInitialize()]
    // public static void MyClassInitialize(TestContext testContext) { }
    //
    // Use ClassCleanup to run code after all tests in a class have run
    // [ClassCleanup()]
    // public static void MyClassCleanup() { }
    //
    // Use TestInitialize to run code before running each test
    // [TestInitialize()]
    // public void MyTestInitialize() { }
    //
    // Use TestCleanup to run code after each test has run
    // [TestCleanup()]
    // public void MyTestCleanup() { }
    //
    #endregion




    private class InspectStartReport : StartListReport
    {
      public InspectStartReport(RaceRun run) : base(run) { }
      public ICollectionView View() => getView();
    }
    private class InspectRunReport : RaceRunResultReport
    {
      public InspectRunReport(RaceRun run) : base(run) { }
      public ICollectionView View() => getView();
    }
    private class InspectRaceReport : RaceResultReport
    {
      public InspectRaceReport(Race race) : base(race) { }
      public ICollectionView View() => getView();
    }
    private class InspectTeamReport : TeamRaceResultReport
    {
      public InspectTeamReport(Race race) : base(race) { }
      public string Title() => getTitle();
    }

    [TestMethod]
    public void PrintGroupings_IndependentFromLiveRanksAndStartOrder()
    {
      var tg = new TestDataGenerator(testContextInstance.TestResultsDirectory);
      var race = tg.Model.GetRace(0);
      var a = tg.createRaceParticipant(cat: tg.findCat('M'));
      var b = tg.createRaceParticipant(cat: tg.findCat('W'));
      var c = tg.createRaceParticipant(cat: tg.findCat('M'));
      foreach (var run in race.GetRuns())
      {
        run.SetRunTime(a, TimeSpan.FromSeconds(10));
        run.SetRunTime(b, TimeSpan.FromSeconds(11));
        run.SetRunTime(c, TimeSpan.FromSeconds(12));
      }
      var firstRun = race.GetRun(0);
      var liveRun = (RaceRunResultViewProvider)firstRun.GetResultViewProvider();
      var liveRace = race.GetResultViewProvider();
      var liveStart = firstRun.GetStartListProvider();
      liveRun.ChangeGrouping("");
      liveRace.ChangeGrouping("");
      liveStart.ChangeGrouping("");
      var liveOrder = liveStart.GetView().Cast<StartListEntry>().Select(r => r.Participant).ToArray();
      Assert.AreSame(liveStart.GetView(), new InspectStartReport(firstRun) { Grouping = "" }.View());
      Assert.AreSame(liveRun.GetView(), new InspectRunReport(firstRun) { Grouping = "" }.View());
      Assert.AreSame(liveRace.GetView(), new InspectRaceReport(race) { Grouping = "" }.View());
      Assert.AreSame(liveRace.GetView(), new InspectRaceReport(race).View());
      var start = new InspectStartReport(firstRun) { Grouping = "Participant.Sex" }.View();
      var runView = new InspectRunReport(firstRun) { Grouping = "Participant.Sex" }.View();
      var raceView = new InspectRaceReport(race) { Grouping = "Participant.Sex" }.View();
      Assert.AreEqual(2, start.Groups.Count);
      Assert.AreEqual(2, runView.Groups.Count);
      Assert.AreEqual(2, raceView.Groups.Count);
      Assert.AreEqual(1u, runView.Cast<RunResultWithPosition>().Single(r => r.Participant == b).Position);
      Assert.AreEqual(1u, raceView.Cast<RaceResultItem>().Single(r => r.Participant == b).Position);
      Assert.AreEqual(2u, liveRun.GetView().Cast<RunResultWithPosition>().Single(r => r.Participant == b).Position);
      Assert.AreEqual(2u, liveRace.GetView().Cast<RaceResultItem>().Single(r => r.Participant == b).Position);
      Assert.AreEqual("", liveRun.ActiveGrouping);
      Assert.AreEqual("", liveRace.ActiveGrouping);
      Assert.AreEqual("", liveStart.ActiveGrouping);
      CollectionAssert.AreEqual(liveOrder, liveStart.GetView().Cast<StartListEntry>().Select(r => r.Participant).ToArray());
      Assert.IsNull(new InspectRaceReport(race) { Grouping = "" }.View().Groups);
      liveRace.ChangeGrouping("Participant.Sex");
      Assert.AreSame(liveRace.GetView(), new InspectRaceReport(race) { Grouping = "Participant.Sex" }.View());
      var overall = new InspectRaceReport(race) { Grouping = "" }.View();
      Assert.IsNull(overall.Groups);
      Assert.AreEqual(2u, overall.Cast<RaceResultItem>().Single(r => r.Participant == b).Position);
      Assert.AreEqual("Participant.Sex", liveRace.ActiveGrouping);
      // The independent print chart must also support a genuinely ungrouped view.
      using (var png = new System.IO.MemoryStream())
      {
        new OfflineChart(500, 500).RenderToImage(png, overall);
        Assert.IsTrue(png.Length > 8);
        CollectionAssert.AreEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 },
          png.ToArray().Take(8).ToArray());
      }
      Assert.AreEqual("Participant.Sex", liveRace.ActiveGrouping);
      liveRace.ChangeGrouping("");
      race.RaceConfiguration.TeamRaceResultConfig = new TeamRaceResultConfig { Modus = PointOrTime.Time };
      Assert.AreEqual("MANNSCHAFTSWERTUNG 1. Durchgang", new InspectTeamReport(race) { SelectedRun = firstRun }.Title());
    }

    internal class DummyRaceReport : PDFRaceReport
    {
      public DummyRaceReport(Race race) : base(race) { }
      protected override string getReportName() { return "DummyName"; }
      protected override string getTitle() { return "DummyTitle"; }
      protected override void addContent(PdfDocument pdf, Document document) { document.Add(new Paragraph("DummyContent")); }
    }

    [TestMethod]
    [DeploymentItem(@"TestOutputs\Base_RaceReport.pdf")]
    [DeploymentItem(@"resources\FreeSans.ttf", @"resources")]
    [DeploymentItem(@"resources\FreeSansBold.ttf", @"resources")]
    [DeploymentItem(@"resources\FreeSansOblique.ttf", @"resources")]
    public void Base_RaceReport()
    {
      TestDataGenerator tg = new TestDataGenerator(testContextInstance.TestResultsDirectory);
      {
        IPDFReport report = new DummyRaceReport(tg.Model.GetRace(0));
        Assert.IsTrue(TestUtilities.GenerateAndCompareAgainstPdf(TestContext, report, @"Base_RaceReport.pdf", 0));
      }
    }

    /// <summary>
    /// The team result report must not crash if team scoring is not configured or no teams exist
    /// </summary>
    [TestMethod]
    [DeploymentItem(@"resources\FreeSans.ttf", @"resources")]
    [DeploymentItem(@"resources\FreeSansBold.ttf", @"resources")]
    [DeploymentItem(@"resources\FreeSansOblique.ttf", @"resources")]
    public void TeamRaceResultReport_WithoutTeams()
    {
      TestDataGenerator tg = new TestDataGenerator(testContextInstance.TestResultsDirectory);
      Race race = tg.Model.GetRace(0);
      var participants = tg.createRaceParticipants(2);
      race.GetRun(0).SetRunTime(participants[0], TimeSpan.FromSeconds(10));

      void generate()
      {
        var ms = new System.IO.MemoryStream();
        new TeamRaceResultReport(race) { WithRaceHeader = false }.Generate(ms);
        Assert.IsTrue(ms.ToArray().Length > 0);
      }

      Assert.IsNull(race.GetTeamResultsViewProvider());
      generate();

      var teamVP = new TeamRaceResultViewProvider(new TeamRaceResultConfig { Modus = PointOrTime.Time, NumberOfMembersMax = 3 });
      teamVP.Init(race, tg.Model);
      race.SetTeamResultsViewProvider(teamVP);
      generate();
    }

    [TestMethod]
    [DeploymentItem(@"TestDataBases\FullTestCases\Case2\1554MSBS.mdb")]
    [DeploymentItem(@"TestDataBases\FullTestCases\Case2\1554MSBS_Slalom.config")]
    [DeploymentItem(@"TestOutputs\1554MSBS\1554MSBS - Zeitnehmer Checkliste 1. Durchgang.pdf")]
    [DeploymentItem(@"resources\FreeSans.ttf", @"resources")]
    [DeploymentItem(@"resources\FreeSansBold.ttf", @"resources")]
    [DeploymentItem(@"resources\FreeSansOblique.ttf", @"resources")]
    public void Integration_1554MSBS_TimerChecklistRun1()
    {
      string dbFilename = TestUtilities.CreateWorkingFileFrom(testContextInstance.TestDeploymentDir, @"1554MSBS.mdb");
      RaceHorologyLib.Database db = new RaceHorologyLib.Database();
      db.Connect(dbFilename);
      AppDataModel model = new AppDataModel(db);

      Race race = model.GetRace(0);

      {
        IPDFReport report = new TimerReport(race.GetRun(0));
        Assert.IsTrue(TestUtilities.GenerateAndCompareAgainstPdf(TestContext, report, @"1554MSBS - Zeitnehmer Checkliste 1. Durchgang.pdf", 0));
      }
    }

    [TestMethod]
    [DeploymentItem(@"TestDataBases\FullTestCases\Case2\1554MSBS.mdb")]
    [DeploymentItem(@"TestDataBases\FullTestCases\Case2\1554MSBS_Slalom.config")]
    [DeploymentItem(@"TestOutputs\1554MSBS\1554MSBS - Zeitnehmer Checkliste 2. Durchgang.pdf")]
    [DeploymentItem(@"resources\FreeSans.ttf", @"resources")]
    [DeploymentItem(@"resources\FreeSansBold.ttf", @"resources")]
    [DeploymentItem(@"resources\FreeSansOblique.ttf", @"resources")]
    public void Integration_1554MSBS_TimerChecklistRun2()
    {
      string dbFilename = TestUtilities.CreateWorkingFileFrom(testContextInstance.TestDeploymentDir, @"1554MSBS.mdb");
      RaceHorologyLib.Database db = new RaceHorologyLib.Database();
      db.Connect(dbFilename);
      AppDataModel model = new AppDataModel(db);

      Race race = model.GetRace(0);

      {
        IPDFReport report = new TimerReport(race.GetRun(1));
        Assert.IsTrue(TestUtilities.GenerateAndCompareAgainstPdf(TestContext, report, @"1554MSBS - Zeitnehmer Checkliste 2. Durchgang.pdf", 0));
      }
    }

    [TestMethod]
    [DeploymentItem(@"TestDataBases\FullTestCases\Case2\1554MSBS.mdb")]
    [DeploymentItem(@"TestDataBases\FullTestCases\Case2\1554MSBS_Slalom.config")]
    [DeploymentItem(@"TestOutputs\1554MSBS\1554MSBS - Startliste 1. Durchgang.pdf")]
    [DeploymentItem(@"resources\FreeSans.ttf", @"resources")]
    [DeploymentItem(@"resources\FreeSansBold.ttf", @"resources")]
    [DeploymentItem(@"resources\FreeSansOblique.ttf" , @"resources")]
    public void Integration_1554MSBS_StartlistRun1()
    {
      string dbFilename = TestUtilities.CreateWorkingFileFrom(testContextInstance.TestDeploymentDir, @"1554MSBS.mdb");
      RaceHorologyLib.Database db = new RaceHorologyLib.Database();
      db.Connect(dbFilename);
      AppDataModel model = new AppDataModel(db);

      Race race = model.GetRace(0);

      {
        IPDFReport report = new StartListReport(race.GetRun(0));
        Assert.IsTrue(TestUtilities.GenerateAndCompareAgainstPdf(TestContext, report, @"1554MSBS - Startliste 1. Durchgang.pdf", 0));
      }
    }


    [TestMethod]
    [DeploymentItem(@"TestDataBases\FullTestCases\Case2\1554MSBS.mdb")]
    [DeploymentItem(@"TestDataBases\FullTestCases\Case2\1554MSBS_Slalom.config")]
    [DeploymentItem(@"TestOutputs\1554MSBS\1554MSBS - Startliste 2. Durchgang.pdf")]
    [DeploymentItem(@"resources\FreeSans.ttf", @"resources")]
    [DeploymentItem(@"resources\FreeSansBold.ttf", @"resources")]
    [DeploymentItem(@"resources\FreeSansOblique.ttf", @"resources")]
    public void Integration_1554MSBS_StartlistRun2()
    {
      string dbFilename = TestUtilities.CreateWorkingFileFrom(testContextInstance.TestDeploymentDir, @"1554MSBS.mdb");
      RaceHorologyLib.Database db = new RaceHorologyLib.Database();
      db.Connect(dbFilename);
      AppDataModel model = new AppDataModel(db);

      Race race = model.GetRace(0);

      {
        IPDFReport report = new StartListReport2ndRun(race.GetRun(1));
        Assert.IsTrue(TestUtilities.GenerateAndCompareAgainstPdf(TestContext, report, @"1554MSBS - Startliste 2. Durchgang.pdf", 0));
      }
    }

    [TestMethod]
    [DeploymentItem(@"TestDataBases\FullTestCases\Case2\1554MSBS.mdb")]
    [DeploymentItem(@"TestDataBases\FullTestCases\Case2\1554MSBS_Slalom.config")]
    [DeploymentItem(@"TestOutputs\1554MSBS\1554MSBS - Vereinsmeldungen.pdf")]
    [DeploymentItem(@"resources\FreeSans.ttf", @"resources")]
    [DeploymentItem(@"resources\FreeSansBold.ttf", @"resources")]
    [DeploymentItem(@"resources\FreeSansOblique.ttf", @"resources")]
    public void Integration_1554MSBS_ClubRegistrations()
    {
      string dbFilename = TestUtilities.CreateWorkingFileFrom(testContextInstance.TestDeploymentDir, @"1554MSBS.mdb");
      RaceHorologyLib.Database db = new RaceHorologyLib.Database();
      db.Connect(dbFilename);
      AppDataModel model = new AppDataModel(db);

      Race race = model.GetRace(0);

      {
        IPDFReport report = new ClubRegistrationReport(race);
        Assert.IsTrue(TestUtilities.GenerateAndCompareAgainstPdf(TestContext, report, @"1554MSBS - Vereinsmeldungen.pdf", 0));
      }
    }

    [TestMethod]
    [DeploymentItem(@"TestDataBases\FullTestCases\Case2\1554MSBS.mdb")]
    [DeploymentItem(@"TestDataBases\FullTestCases\Case2\1554MSBS_Slalom.config")]
    [DeploymentItem(@"TestOutputs\1554MSBS\1554MSBS - Ergebnis 1. Durchgang.pdf")]

    [DeploymentItem(@"resources\FreeSans.ttf", @"resources")]
    [DeploymentItem(@"resources\FreeSansBold.ttf", @"resources")]
    [DeploymentItem(@"resources\FreeSansOblique.ttf", @"resources")]
    public void Integration_1554MSBS_ResultRun1()
    {
      string dbFilename = TestUtilities.CreateWorkingFileFrom(testContextInstance.TestDeploymentDir, @"1554MSBS.mdb");
      RaceHorologyLib.Database db = new RaceHorologyLib.Database();
      db.Connect(dbFilename);
      AppDataModel model = new AppDataModel(db);

      Race race = model.GetRace(0);

      {
        IPDFReport report = new RaceRunResultReport(race.GetRun(0));
        Assert.IsTrue(TestUtilities.GenerateAndCompareAgainstPdf(TestContext, report, @"1554MSBS - Ergebnis 1. Durchgang.pdf", 0));
      }
    }

    [TestMethod]
    [DeploymentItem(@"TestDataBases\FullTestCases\Case2\1554MSBS.mdb")]
    [DeploymentItem(@"TestDataBases\FullTestCases\Case2\1554MSBS_Slalom.config")]
    [DeploymentItem(@"TestOutputs\1554MSBS\1554MSBS - Ergebnis 2. Durchgang.pdf")]
    [DeploymentItem(@"resources\FreeSans.ttf", @"resources")]
    [DeploymentItem(@"resources\FreeSansBold.ttf", @"resources")]
    [DeploymentItem(@"resources\FreeSansOblique.ttf", @"resources")]
    public void Integration_1554MSBS_ResultRun2()
    {
      string dbFilename = TestUtilities.CreateWorkingFileFrom(testContextInstance.TestDeploymentDir, @"1554MSBS.mdb");
      RaceHorologyLib.Database db = new RaceHorologyLib.Database();
      db.Connect(dbFilename);
      AppDataModel model = new AppDataModel(db);

      Race race = model.GetRace(0);

      {
        IPDFReport report = new RaceRunResultReport(race.GetRun(1));
        Assert.IsTrue(TestUtilities.GenerateAndCompareAgainstPdf(TestContext, report, @"1554MSBS - Ergebnis 2. Durchgang.pdf", 0));
      }
    }

    [TestMethod]
    [DeploymentItem(@"TestDataBases\FullTestCases\Case2\1554MSBS.mdb")]
    [DeploymentItem(@"TestDataBases\FullTestCases\Case2\1554MSBS_Slalom.config")]
    [DeploymentItem(@"TestOutputs\1554MSBS\1554MSBS - Ergebnis Gesamt.pdf")]
    [DeploymentItem(@"resources\FreeSans.ttf", @"resources")]
    [DeploymentItem(@"resources\FreeSansBold.ttf", @"resources")]
    [DeploymentItem(@"resources\FreeSansOblique.ttf", @"resources")]
    public void Integration_1554MSBS_ResultFinal()
    {
      string dbFilename = TestUtilities.CreateWorkingFileFrom(testContextInstance.TestDeploymentDir, @"1554MSBS.mdb");
      RaceHorologyLib.Database db = new RaceHorologyLib.Database();
      db.Connect(dbFilename);
      AppDataModel model = new AppDataModel(db);

      Race race = model.GetRace(0);

      {
        IPDFReport report = new RaceResultReport(race);
        Assert.IsTrue(TestUtilities.GenerateAndCompareAgainstPdf(TestContext, report, @"1554MSBS - Ergebnis Gesamt.pdf", 0));
      }
    }
    [TestMethod]
    [DeploymentItem(@"resources\FreeSans.ttf", @"resources")]
    [DeploymentItem(@"resources\FreeSansBold.ttf", @"resources")]
    [DeploymentItem(@"resources\FreeSansOblique.ttf", @"resources")]
    public void TeamReport_OptionalPercentageAndPointsColumns()
    {
      var tg = new TestDataGenerator(testContextInstance.TestResultsDirectory);
      var race = tg.Model.GetRace(0);
      var team = new Team("1", null, "Team PDF", 1);
      var a = tg.createRaceParticipant(cat: tg.findCat('M'));
      var b = tg.createRaceParticipant(cat: tg.findCat('M'));
      a.Participant.Team = b.Participant.Team = team;
      race.GetRun(0).SetRunTime(a, TimeSpan.FromSeconds(10));
      race.GetRun(0).SetRunTime(b, TimeSpan.FromSeconds(20));
      var cfg = new TeamRaceResultConfig { Modus = PointOrTime.Time, NumberOfMembersMax = 2,
        GenderMode = TeamGenderMode.Mixed, QuotaFailure = TeamQuotaFailure.FixedPenalty, Penalty_TimeInSeconds = 5, Penalty_Points = 5 };
      foreach (var fields in new[] { new string[0], new[] { "Percentage" },
        new[] { "Code", "Year", "Nation", "Club", "Points", "Percentage" } })
      {
        race.RaceConfiguration.ActiveFields = new List<string>(fields);
        foreach (var mode in new[] { PointOrTime.Time, PointOrTime.Points, PointOrTime.RacePoints, PointOrTime.PlacementPoints, PointOrTime.Deficit, PointOrTime.PlacementPointsPerRun })
        {
          cfg.Modus = mode;
          race.RaceConfiguration.TeamRaceResultConfig = cfg;
          var vp = new TeamRaceResultViewProvider(cfg);
          vp.Init(race, tg.Model);
          race.SetTeamResultsViewProvider(vp);
          var report = new TeamRaceResultReport(race) { WithRaceHeader = false, PrintNonConsideredTeamParticipants = true };
          using (var stream = new System.IO.MemoryStream())
          {
            report.Generate(stream);
            using (var pdf = new PdfDocument(new PdfReader(new System.IO.MemoryStream(stream.ToArray()))))
            {
              var text = new StringBuilder();
              for (int page = 1; page <= pdf.GetNumberOfPages(); page++)
                text.AppendLine(iText.Kernel.Pdf.Canvas.Parser.PdfTextExtractor.GetTextFromPage(pdf.GetPage(page)));
              string result = System.Text.RegularExpressions.Regex.Replace(text.ToString(), @"\s+", " ");
              StringAssert.Contains(result, "Team PDF");
              if (mode == PointOrTime.Time || mode == PointOrTime.Deficit)
              {
                StringAssert.Contains(result, "Strafe");
                StringAssert.Contains(result, "Gesamt");
                if (mode == PointOrTime.Deficit) StringAssert.Contains(result, "Rückstand");
                Assert.AreEqual(Array.IndexOf(fields, "Percentage") >= 0, result.Contains("Diff [%]"));
              }
              else
              {
                StringAssert.Contains(result, "Punkte");
                Assert.IsFalse(result.Contains("Diff [%]"));
                Assert.AreEqual(mode != PointOrTime.Points, result.Contains("Strafe"));
                if (mode == PointOrTime.PlacementPointsPerRun)
                {
                  StringAssert.Contains(result, "Pkt. L1");
                  StringAssert.Contains(result, "Platzierungspunkte je Lauf");
                }
              }
            }
          }
        }
      }
      race.SetTeamResultsViewProvider(null);
    }

    [TestMethod]
    [DeploymentItem(@"resources\FreeSans.ttf", @"resources")]
    [DeploymentItem(@"resources\FreeSansBold.ttf", @"resources")]
    [DeploymentItem(@"resources\FreeSansOblique.ttf", @"resources")]
    public void TeamReport_RunColumnsWithoutPenaltyAndExcludedMember()
    {
      foreach (uint runs in new uint[] { 1, 2 })
      {
        var tg = new TestDataGenerator(testContextInstance.TestResultsDirectory);
        var race = tg.Model.GetRace(0);
        race.UpdateNumberOfRuns(runs);
        var team = new Team("1", null, "Team without penalty", 1);
        var a = tg.createRaceParticipant(cat: tg.findCat('M'));
        var b = tg.createRaceParticipant(cat: tg.findCat('M'));
        a.Participant.Team = b.Participant.Team = team;
        foreach (var run in race.GetRuns())
        {
          run.SetRunTime(a, TimeSpan.FromSeconds(10));
          run.SetRunTime(b, TimeSpan.FromSeconds(20));
        }
        var cfg = new TeamRaceResultConfig { Modus = PointOrTime.Time, NumberOfMembersMax = 1,
          Title = "Familienwertung", GenderMode = TeamGenderMode.Any, QuotaFailure = TeamQuotaFailure.FixedPenalty,
          Penalty_TimeInSeconds = 5 };
        race.RaceConfiguration.TeamRaceResultConfig = cfg;
        using (var vp = new TeamRaceResultViewProvider(cfg))
        {
          vp.Init(race, tg.Model);
          race.SetTeamResultsViewProvider(vp);
          var report = new TeamRaceResultReport(race) { WithRaceHeader = false };
          using (var stream = new System.IO.MemoryStream())
          {
            report.Generate(stream);
            using (var pdf = new PdfDocument(new PdfReader(new System.IO.MemoryStream(stream.ToArray()))))
            {
              var text = new StringBuilder();
              for (int page = 1; page <= pdf.GetNumberOfPages(); page++)
                text.AppendLine(iText.Kernel.Pdf.Canvas.Parser.PdfTextExtractor.GetTextFromPage(pdf.GetPage(page)));
              string result = System.Text.RegularExpressions.Regex.Replace(text.ToString(), @"\s+", " ");
              StringAssert.Contains(result, "FAMILIENWERTUNG");
              StringAssert.Contains(result, "Mannschaftswertung nach: Zeit");
              StringAssert.Contains(result, runs == 1 ? "Laufzeit" : "Lauf 2");
              Assert.AreEqual(runs > 1, result.Contains("Gesamt"));
              Assert.IsFalse(result.Contains("Strafe"));
              Assert.IsFalse(result.Contains("(nicht gewertet)"));
              Assert.IsTrue(result.Contains("(") && result.Contains(")"));
            }
          }
        }
        race.SetTeamResultsViewProvider(null);
      }
    }

    [TestMethod]
    [DeploymentItem(@"resources\FreeSans.ttf", @"resources")]
    [DeploymentItem(@"resources\FreeSansBold.ttf", @"resources")]
    [DeploymentItem(@"resources\FreeSansOblique.ttf", @"resources")]
    public void TeamReport_PerRunPointsWithDisqualificationAndChangingMembers()
    {
      var tg = new TestDataGenerator(testContextInstance.TestResultsDirectory);
      var race = tg.Model.GetRace(0);
      race.UpdateNumberOfRuns(2);
      race.RaceConfiguration.ActiveFields = new List<string> { "Nation", "Percentage" };
      var team = new Team("1", null, "Laufpunkte Team", 1);
      var entries = tg.createRaceParticipants(3, cat: tg.findCat('M'));
      for (int i = 0; i < entries.Count; i++)
      {
        entries[i].Participant.Team = team;
        entries[i].Participant.Nation = "BAY";
        race.GetRun(0).SetRunTime(entries[i], TimeSpan.FromSeconds(10 + i));
      }
      race.GetRun(1).SetRunTime(entries[1], TimeSpan.FromSeconds(12));
      race.GetRun(1).SetRunTime(entries[2], TimeSpan.FromSeconds(10));
      race.GetRun(1).SetResultCode(entries[0], RunResult.EResultCode.DIS);
      var cfg = new TeamRaceResultConfig { Modus = PointOrTime.PlacementPointsPerRun, RunSelection = TeamRunSelection.PerRun,
        NumberOfMembersMax = 2 };
      race.RaceConfiguration.TeamRaceResultConfig = cfg;
      var vp = new TeamRaceResultViewProvider(cfg);
      vp.Init(race, tg.Model);
      race.SetTeamResultsViewProvider(vp);
      var report = new TeamRaceResultReport(race) { WithRaceHeader = false };
      using (var stream = new System.IO.MemoryStream())
      {
        report.Generate(stream);
        using (var pdf = new PdfDocument(new PdfReader(new System.IO.MemoryStream(stream.ToArray()))))
        {
          var text = new StringBuilder();
          for (int page = 1; page <= pdf.GetNumberOfPages(); page++)
            text.AppendLine(iText.Kernel.Pdf.Canvas.Parser.PdfTextExtractor.GetTextFromPage(pdf.GetPage(page)));
          string result = System.Text.RegularExpressions.Regex.Replace(text.ToString(), @"\s+", " ");
          StringAssert.Contains(result, "Pkt. L1");
          StringAssert.Contains(result, "Pkt. L2");
          StringAssert.Contains(result, "Gesamt");
          StringAssert.Contains(result, 54.0.ToString("0.00"));
          StringAssert.Contains(result, RunResult.EResultCode.DIS.Format());
          Assert.IsFalse(result.Contains("Diff [%]"));
        }
      }
      // A separate report for run 1 must not change the live provider's grouping.
      vp.ChangeGrouping("Participant.Nation");
      report.SelectedRun = race.GetRun(0);
      report.Grouping = "Team.Group";
      using (var stream = new System.IO.MemoryStream())
      {
        report.Generate(stream);
        using (var pdf = new PdfDocument(new PdfReader(new System.IO.MemoryStream(stream.ToArray()))))
        {
          var text = iText.Kernel.Pdf.Canvas.Parser.PdfTextExtractor.GetTextFromPage(pdf.GetPage(1));
          StringAssert.Contains(text, "MANNSCHAFTSWERTUNG 1. Durchgang");
          StringAssert.Contains(text, 27.0.ToString("0.00"));
          StringAssert.Contains(text, "Ohne Angabe");
          Assert.IsFalse(text.Contains("Pkt. L2"));
        }
      }
      Assert.AreEqual("Participant.Nation", vp.TeamGrouping);
      race.SetTeamResultsViewProvider(null);
    }

    [TestMethod]
    [DeploymentItem(@"resources\FreeSans.ttf", @"resources")]
    [DeploymentItem(@"resources\FreeSansBold.ttf", @"resources")]
    [DeploymentItem(@"resources\FreeSansOblique.ttf", @"resources")]
    public void TeamReport_LongTeamSplitsWithOpeningMembersAndShortPendingStatus()
    {
      var tg = new TestDataGenerator(testContextInstance.TestResultsDirectory);
      var race = tg.Model.GetRace(0);
      race.RaceConfiguration.ActiveFields = new List<string> { "Code", "Year", "Nation", "Club", "Percentage" };
      var team = new Team("1", null, "SplitTeamMarker", 1);
      var runners = tg.createRaceParticipants(80, cat: tg.findCat('M'));
      for (int i = 0; i < runners.Count; i++)
      {
        runners[i].Participant.Team = team;
        runners[i].Participant.Name = "RunnerMarker" + i.ToString("D2");
        runners[i].Participant.Nation = "BAY";
        if (i < 3)
          foreach (var run in race.GetRuns()) run.SetRunTime(runners[i], TimeSpan.FromSeconds(10 + i));
      }
      var cfg = new TeamRaceResultConfig { Modus = PointOrTime.Time, NumberOfMembersMax = 3 };
      race.RaceConfiguration.TeamRaceResultConfig = cfg;
      using (var vp = new TeamRaceResultViewProvider(cfg))
      {
        vp.Init(race, tg.Model);
        race.SetTeamResultsViewProvider(vp);
        var report = new TeamRaceResultReport(race) { WithRaceHeader = false };
        using (var stream = new System.IO.MemoryStream())
        {
          report.Generate(stream);
          using (var pdf = new PdfDocument(new PdfReader(new System.IO.MemoryStream(stream.ToArray()))))
          {
            Assert.IsTrue(pdf.GetNumberOfPages() > 1);
            var first = iText.Kernel.Pdf.Canvas.Parser.PdfTextExtractor.GetTextFromPage(pdf.GetPage(1));
            StringAssert.Contains(first, "SplitTeamMarker");
            StringAssert.Contains(first, "RunnerMarker00");
            StringAssert.Contains(first, "RunnerMarker01");
            StringAssert.Contains(first, "BAY");
            Assert.IsFalse(first.Contains("Ausstehend"));
            var all = new StringBuilder();
            for (int page = 1; page <= pdf.GetNumberOfPages(); page++)
              all.AppendLine(iText.Kernel.Pdf.Canvas.Parser.PdfTextExtractor.GetTextFromPage(pdf.GetPage(page)));
            Assert.IsFalse(all.ToString().Contains("Ausstehend"));
            Assert.IsFalse(all.ToString().Contains("KAMPFGERICHT / JURY"));
            StringAssert.Contains(all.ToString(), "RunnerMarker79");
          }
        }
      }
      race.SetTeamResultsViewProvider(null);
    }

  }
}
