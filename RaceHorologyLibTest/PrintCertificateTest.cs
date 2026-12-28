using Microsoft.VisualStudio.TestTools.UnitTesting;
using RaceHorologyLib;
using System;
using System.Threading;
using System.Collections.Generic;
using System.Text;
using System.Linq;

namespace RaceHorologyLibTest
{
  /// <summary>
  /// Summary description for PrintCertificateTest
  /// </summary>
  [TestClass]
  public class PrintCertificateTest
  {
    public PrintCertificateTest()
    {
      //
      // TODO: Add constructor logic here
      //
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

    /// <summary>
    /// Creates the certificates report with all fonts mapped to the bundled FreeSans,
    /// so the generated PDF does not depend on the Windows fonts installed on the machine
    /// </summary>
    static Certificates createCertificates(Race race, bool generateTemplate = false)
    {
      string freeSans = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(Certificates).Assembly.Location), @"resources\FreeSans.ttf");
      return new Certificates(race, 10, generateTemplate) { FontFileResolver = (fontName) => freeSans };
    }

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    [DeploymentItem(@"resources\FreeSans.ttf", @"resources")]
    public void TeamCertificates_CommonOrScoringMembers(bool sumRuns)
    {
      var tg = new TestDataGenerator(testContextInstance.TestResultsDirectory);
      var race = tg.Model.GetRace(0);
      race.UpdateNumberOfRuns(2);
      race.RaceConfiguration.RaceResultView = sumRuns ? "RaceResult_Sum" : "RaceResult_BestOfTwo";
      var individual = new RaceResultViewProvider(sumRuns ? RaceResultViewProvider.TimeCombination.Sum : RaceResultViewProvider.TimeCombination.BestRun);
      individual.Init(race, tg.Model);
      race.SetResultViewProvider(individual);
      var team = new Team("1", new TeamGroup("1", "Teamgruppe A", 1), "Team ABC", 1);
      var model = new PrintCertificateModel();
      string[] fields = { "<Vorname Name>", "<Mannschaft>", "<Mannschaftsgruppe>", "<Wertung>",
        "<Mannschaftsmitglieder>", "<Platz>", "<Zeit>", "<Punkte>" };
      for (int i = 0; i < fields.Length; i++)
        model.TextItems.Add(new PrintCertificateModel.TextItem { Text = fields[i], Font = "Arial, 12", HPos = 200, VPos = 200 + i * 150 });
      ((DummyDataBase)tg.Model.GetDB()).CertificateModelOverride = model;
      var entries = tg.createRaceParticipants(3, cat: tg.findCat('M'));
      string[] firstNames = { "Alex", "Robin", "Casey" };
      string[] lastNames = { "Testname A", "Testname B", "Testname C" };
      string[] printedNames = { "Alex TESTNAME A", "Robin TESTNAME B", "Casey TESTNAME C" };
      for (int i = 0; i < entries.Count; i++)
      {
        entries[i].Participant.Firstname = firstNames[i];
        entries[i].Participant.Name = lastNames[i];
      }
      for (int i = 0; i < entries.Count; i++)
      {
        entries[i].Participant.Team = team;
        foreach (var run in race.GetRuns()) run.SetRunTime(entries[i], TimeSpan.FromSeconds(10 + i));
      }
      race.RaceConfiguration.TeamRaceResultConfig = new TeamRaceResultConfig { Title = "Testwertung", Modus = PointOrTime.Time, NumberOfMembersMax = 2 };
      var expectedTime = ((TimeSpan?)TimeSpan.FromSeconds(sumRuns ? 42 : 21)).ToRaceTimeString();
      var report = createCertificates(race);
      report.TeamStandingSlot = 1;
      foreach (var mode in new[] { PointOrTime.Time, PointOrTime.RacePoints })
      foreach (bool perMember in new[] { false, true })
      {
        race.RaceConfiguration.ValueF = 1000;
        race.RaceConfiguration.TeamRaceResultConfig.Modus = mode;
        report.CertificatePerScoringMember = perMember;
        using (var stream = new System.IO.MemoryStream())
        {
          report.Generate(stream);
          using (var pdf = new iText.Kernel.Pdf.PdfDocument(new iText.Kernel.Pdf.PdfReader(new System.IO.MemoryStream(stream.ToArray()))))
          {
            Assert.AreEqual(perMember ? 2 : 1, pdf.GetNumberOfPages());
            var pageTexts = Enumerable.Range(1, pdf.GetNumberOfPages()).Select(page =>
              iText.Kernel.Pdf.Canvas.Parser.PdfTextExtractor.GetTextFromPage(pdf.GetPage(page))).ToList();
            foreach (var pageText in pageTexts)
            {
              StringAssert.Contains(pageText, "Team ABC");
              StringAssert.Contains(pageText, "Teamgruppe A");
              StringAssert.Contains(pageText, "Testwertung");
              StringAssert.Contains(pageText, "Alex TESTNAME A, Robin TESTNAME B");
              Assert.IsFalse(pageText.Contains(printedNames[2]));
              Assert.IsFalse(pageText.Contains("Testname A, Alex"));
              StringAssert.Contains(pageText, expectedTime);
              if (mode == PointOrTime.RacePoints)
                StringAssert.Contains(pageText, 100.0.ToString("0.00"));
              Assert.IsFalse(pageText.Contains("<"));
            }
            if (perMember)
            {
              // First line is the recipient, not the team name; the member list appears on both pages.
              var recipients = pageTexts.Select(t => t.Split('\n')[0].Trim()).ToList();
              CollectionAssert.AreEquivalent(new[] { printedNames[0], printedNames[1] }, recipients);
            }
          }
        }
      }
    }

    [TestMethod]
    [DeploymentItem(@"resources\FreeSans.ttf", @"resources")]
    public void IndividualCertificates_IndependentGroupingAndNameFormat()
    {
      var tg = new TestDataGenerator(testContextInstance.TestResultsDirectory);
      var race = tg.Model.GetRace(0);
      var a = tg.createRaceParticipant(cat: tg.findCat('M'));
      var b = tg.createRaceParticipant(cat: tg.findCat('W'));
      var c = tg.createRaceParticipant(cat: tg.findCat('M'));
      a.Participant.Firstname = "Alex"; a.Participant.Name = "Testname A";
      b.Participant.Firstname = "Sam"; b.Participant.Name = "Müster";
      c.Participant.Firstname = "Robin"; c.Participant.Name = "Testname B";
      foreach (var run in race.GetRuns())
      {
        run.SetRunTime(a, TimeSpan.FromSeconds(10));
        run.SetRunTime(b, TimeSpan.FromSeconds(11));
        run.SetRunTime(c, TimeSpan.FromSeconds(12));
      }
      var live = race.GetResultViewProvider();
      live.ChangeGrouping("");
      var model = new PrintCertificateModel();
      model.TextItems.Add(new PrintCertificateModel.TextItem { Text = "<Vorname Name> – <Platz>", Font = "Arial, 12", HPos = 200, VPos = 200 });
      model.TextItems.Add(new PrintCertificateModel.TextItem { Text = "<Nachname>", Font = "Arial, 12", HPos = 200, VPos = 400 });
      ((DummyDataBase)tg.Model.GetDB()).CertificateModelOverride = model;
      var report = createCertificates(race);
      report.MaxCertificatesPerGroup = 1;
      foreach (string grouping in new[] { "Participant.Sex", "" })
      {
        report.IndividualGrouping = grouping;
        using (var stream = new System.IO.MemoryStream())
        {
          report.Generate(stream);
          using (var pdf = new iText.Kernel.Pdf.PdfDocument(new iText.Kernel.Pdf.PdfReader(new System.IO.MemoryStream(stream.ToArray()))))
          {
            Assert.AreEqual(grouping == "" ? 1 : 2, pdf.GetNumberOfPages());
            var printed = string.Join("\n", Enumerable.Range(1, pdf.GetNumberOfPages()).Select(page =>
              iText.Kernel.Pdf.Canvas.Parser.PdfTextExtractor.GetTextFromPage(pdf.GetPage(page))));
            StringAssert.Contains(printed, "Alex TESTNAME A");
            Assert.AreEqual(grouping != "", printed.Contains("Sam MÜSTER"));
            Assert.IsFalse(printed.Contains("Robin TESTNAME B"));
            Assert.IsFalse(printed.Contains("Testname A, Alex"));
          }
        }
        Assert.AreEqual("", live.ActiveGrouping);
        Assert.AreEqual(2u, live.GetView().Cast<RaceResultItem>().Single(r => r.Participant == b).Position);
      }
    }

    [TestMethod]
    [DeploymentItem(@"resources\FreeSans.ttf", @"resources")]
    [DeploymentItem(@"TestOutputs\Certificate_Empty.pdf")]
    public void Certificate_Empty()
    {
      string workingDir = TestUtilities.CreateWorkingFolder(testContextInstance.TestDeploymentDir);

      TestDataGenerator tg = new TestDataGenerator(workingDir);
      {
        IPDFReport report = createCertificates(tg.Model.GetRace(0));
        Assert.IsTrue(TestUtilities.GenerateAndCompareAgainstPdf(TestContext, report, @"Certificate_Empty.pdf", 0));
      }
    }

    [TestMethod]
    [DeploymentItem(@"resources\FreeSans.ttf", @"resources")]
    [DeploymentItem(@"TestDataBases\FullTestCases\Case2\1554MSBS.mdb")]
    [DeploymentItem(@"TestDataBases\FullTestCases\Case2\1554MSBS_Slalom.config")]
    [DeploymentItem(@"TestOutputs\1554MSBS\1554MSBS - Urkunden.pdf")]
    public void Integration_1554MSBS_Certificates()
    {
      string dbFilename = TestUtilities.CreateWorkingFileFrom(testContextInstance.TestDeploymentDir, @"1554MSBS.mdb");
      RaceHorologyLib.Database db = new RaceHorologyLib.Database();
      db.Connect(dbFilename);
      AppDataModel model = new AppDataModel(db);

      Race race = model.GetRace(0);
      {
        IPDFReport report = createCertificates(race);
        string candidate = Environment.GetEnvironmentVariable("RH_CERTIFICATE_REFERENCE_CANDIDATE");
        if (string.IsNullOrWhiteSpace(candidate))
          Assert.IsTrue(TestUtilities.GenerateAndCompareAgainstPdf(TestContext, report, @"1554MSBS - Urkunden.pdf", 1));
        else
        {
          // Explicitly requested by the reference-review process. Never overwrite the
          // repository fixture automatically: generate and validate a separate candidate.
          string output = System.IO.Path.GetFullPath(candidate);
          string raw = output + ".raw.pdf";
          Assert.IsFalse(System.IO.File.Exists(output), "Candidate already exists.");
          Assert.IsFalse(System.IO.File.Exists(raw), "Temporary candidate already exists.");
          try
          {
            report.Generate(raw, new DateTime(2023, 1, 1, 10, 0, 0));
            using (var pdf = new iText.Kernel.Pdf.PdfDocument(new iText.Kernel.Pdf.PdfReader(raw), new iText.Kernel.Pdf.PdfWriter(output)))
            {
              // Remove optional XMP metadata as well as volatile Info timestamps.
              pdf.GetCatalog().GetPdfObject().Remove(iText.Kernel.Pdf.PdfName.Metadata);
              var info = pdf.GetTrailer().GetAsDictionary(iText.Kernel.Pdf.PdfName.Info);
              if (info != null)
              {
                info.Remove(iText.Kernel.Pdf.PdfName.CreationDate);
                info.Remove(iText.Kernel.Pdf.PdfName.ModDate);
              }
            }
            using (var candidatePdf = new iText.Kernel.Pdf.PdfDocument(new iText.Kernel.Pdf.PdfReader(output)))
            {
              Assert.AreEqual(39, candidatePdf.GetNumberOfPages(), "Unexpected reference page count.");
              Assert.IsFalse(candidatePdf.GetCatalog().GetPdfObject().ContainsKey(iText.Kernel.Pdf.PdfName.Metadata), "Unexpected XMP metadata.");
              var info = candidatePdf.GetTrailer().GetAsDictionary(iText.Kernel.Pdf.PdfName.Info);
              Assert.IsTrue(info == null || (!info.ContainsKey(iText.Kernel.Pdf.PdfName.CreationDate)
                && !info.ContainsKey(iText.Kernel.Pdf.PdfName.ModDate)), "Reference contains a save timestamp.");
            }
            TestContext.WriteLine("Urkunden-Referenzkandidat für Sichtprüfung erzeugt: " + output);
          }
          finally
          {
            if (System.IO.File.Exists(raw)) System.IO.File.Delete(raw);
          }
        }
      }
    }


    [TestMethod]
    [DeploymentItem(@"resources\FreeSans.ttf", @"resources")]
    [DeploymentItem(@"TestOutputs\Certificate_Template.pdf")]
    public void Certificate_Template()
    {
      string workingDir = TestUtilities.CreateWorkingFolder(testContextInstance.TestDeploymentDir);

      TestDataGenerator tg = new TestDataGenerator(workingDir);
      {
        IPDFReport report = createCertificates(tg.Model.GetRace(0), true);
        Assert.IsTrue(TestUtilities.GenerateAndCompareAgainstPdf(TestContext, report, @"Certificate_Template.pdf", 1));
      }
    }

  }
}
