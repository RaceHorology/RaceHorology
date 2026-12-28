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
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace RaceHorologyLibTest
{
  /// <summary>
  /// Summary description for AppDataModelTest
  /// </summary>
  [TestClass]
  public class AppDataModelTest
  {
    public AppDataModelTest()
    {
      SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());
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

    [TestMethod]
    [DeploymentItem(@"TestDataBases\TestDB_LessParticipants_MultipleRacesNoStartnumber.mdb")]
    public void RaceParticpant1()
    {
      string dbFilename = TestUtilities.CreateWorkingFileFrom(testContextInstance.TestDeploymentDir, @"TestDB_LessParticipants_MultipleRacesNoStartnumber.mdb");
      RaceHorologyLib.Database db = new RaceHorologyLib.Database();
      db.Connect(dbFilename);

      AppDataModel model = new AppDataModel(db);
      var race = model.GetRace(0);
      Assert.AreEqual(Race.ERaceType.DownHill, race.RaceType); // Check that the correct race has been selected

      var rps = race.GetParticipants().ToList();
      rps.Sort(Comparer<RaceParticipant>.Create((x, y) => x.Name.CompareTo(y.Name)));

      // TEST: Remove particpant
      race.GetParticipants().Remove(rps[0]); // "Nachname 1"
      Assert.IsNull(race.GetParticipants().FirstOrDefault(p => p.Name == "Nachname 1"));

      // TEST: Add particpant
      var p7 = model.GetParticipants().First(p => p.Name == "Nachname 7");
      race.AddParticipant(p7);
      Assert.IsNotNull(race.GetParticipants().FirstOrDefault(p => p.Name == "Nachname 7"));

      model = null;
      db.Close();


      // TEST: Cross-Check whether the startnumbers have been stored in DataBase
      RaceHorologyLib.Database db2 = new RaceHorologyLib.Database();
      db2.Connect(dbFilename);
      AppDataModel model2 = new AppDataModel(db2);
      Assert.IsNull(model2.GetRace(0).GetParticipants().FirstOrDefault(p => p.Name == "Nachname 1"));
      Assert.IsNotNull(model2.GetRace(0).GetParticipants().FirstOrDefault(p => p.Name == "Nachname 7"));
      return;
    }


    /// <summary>
    /// Tests whether deactivated participants are imported correctly.
    /// Especially, it tests whether a potential time measurement is not imported in that case.
    /// </summary>
    [TestMethod]
    [DeploymentItem(@"TestDataBases\TestDB_DeactivatedParticipants.mdb")]
    public void Race_DeactivatedParticipant()
    {
      string dbFilename = TestUtilities.CreateWorkingFileFrom(testContextInstance.TestDeploymentDir, @"TestDB_DeactivatedParticipants.mdb");
      RaceHorologyLib.Database db = new RaceHorologyLib.Database();
      db.Connect(dbFilename);

      AppDataModel model = new AppDataModel(db);
      var race = model.GetRace(0);

      void verifyParticpants_1()
      {
        Assert.AreEqual(2, model.GetParticipants().Count);
        Assert.AreEqual(1, race.GetParticipants().Count);
        Assert.AreEqual(1, race.GetRun(0).GetResultList().Count);
        Assert.AreEqual("N1", race.GetRun(0).GetResultList()[0].Participant.Name);
        Assert.AreEqual(1U, race.GetRun(0).GetResultList()[0].StartNumber);
      }

      void verifyParticpants_2()
      {
        Assert.AreEqual(2, race.GetParticipants().Count);
        Assert.AreEqual(2, race.GetRun(0).GetResultList().Count);
        {
          var rr = race.GetRun(0).GetResultList().First((p) => p.Name == "N1");
          Assert.AreEqual("N1", rr.Participant.Name);
          Assert.AreEqual(1U, rr.Participant.StartNumber);
          Assert.IsNotNull(rr.Runtime);
        }
        {
          var rr = race.GetRun(0).GetResultList().First((p) => p.Name == "N2");
          Assert.AreEqual("N2", rr.Participant.Name);
          Assert.AreEqual(2U, rr.Participant.StartNumber);
          Assert.IsNotNull(rr.Runtime);
        }
      }

      verifyParticpants_1();
      // Add the race participant, check whether the time is available
      race.AddParticipant(model.GetParticipants().First((p) => p.Name == "N2"));
      verifyParticpants_2();

      // Remove participant
      race.RemoveParticipant(model.GetParticipants().First((p) => p.Name == "N2"));
      verifyParticpants_1();

      // Re-add/re-enable the race participant, check whether the saved time data is available
      race.AddParticipant(model.GetParticipants().First((p) => p.Name == "N2"));
      verifyParticpants_2();
    }


    class TestEventFired
    {
      RaceParticipant firedAdd, firedRemove;
      public TestEventFired(RaceRun rr, Action<RaceRun, RaceRun.OnTrackChangedHandler> register)
      {
        register(rr, OnFiredHandler);
        firedAdd = null;
        firedRemove = null;
      }

      void OnFiredHandler(object o, RaceParticipant participantEnteredTrack, RaceParticipant participantLeftTrack, RunResult currentRunResult)
      {
        firedAdd = participantEnteredTrack;
        firedRemove = participantLeftTrack;
      }

      public RaceParticipant HasFiredAdd(bool reset = true)
      {
        RaceParticipant b = firedAdd;
        if (reset)
          firedAdd = null;
        return b;
      }

      public RaceParticipant HasFiredRemove(bool reset = true)
      {
        RaceParticipant b = firedRemove;
        if (reset)
          firedRemove = null;
        return b;
      }

    }


    [TestMethod]
    public void Race_ParticpantDeleted()
    {
      TestDataGenerator tg = new TestDataGenerator();
      tg.createRaceParticipants(2);

      Assert.AreEqual(2, tg.Model.GetRace(0).GetParticipants().Count);

      tg.Model.GetParticipants().RemoveAt(0);
      Assert.AreEqual(1, tg.Model.GetRace(0).GetParticipants().Count);
    }


    /// <summary>
    /// Tests RaceRun SetXXXTime() methods which are typically called by
    /// (a) Time computer (e.g. @see LiveTimingMeasurement)
    /// (b) Interactive entering timing
    /// </summary>
    [TestMethod]
    public void RaceRun_Timing_Scenario()
    {
      TestDataGenerator tg = new TestDataGenerator();

      tg.createRaceParticipants(2);

      var race = tg.Model.GetRace(0);
      var run = race.GetRun(0);

      TestEventFired eventTesterOnTrack = new TestEventFired(run, (r, h) => r.OnTrackChanged += h);
      TestEventFired eventTesterInFinish = new TestEventFired(run, (r, h) => r.InFinishChanged += h);

      // Initially, there aren't any results
      Assert.AreEqual(0, run.GetResultList().Count);
      Assert.AreEqual(0, run.GetOnTrackList().Count);
      Assert.IsFalse(run.IsOrWasOnTrack(race.GetParticipant(1)));
      Assert.IsFalse(run.HasResults());
      Assert.IsNull(eventTesterOnTrack.HasFiredAdd());
      Assert.IsNull(eventTesterInFinish.HasFiredAdd());


      // Scenario A: Start / FinishTime
      run.SetStartTime(race.GetParticipant(1), new TimeSpan(8, 0, 0));
      Assert.AreEqual(1, run.GetResultList().Count);
      Assert.AreEqual(1U, run.GetResultList()[0].StartNumber);
      Assert.AreEqual(1, run.GetOnTrackList().Count);
      Assert.AreEqual(1U, run.GetOnTrackList()[0].StartNumber);
      Assert.AreEqual(1U, eventTesterOnTrack.HasFiredAdd().StartNumber);
      Assert.AreEqual(0, run.GetInFinishList().Count);
      Assert.IsNull(eventTesterInFinish.HasFiredAdd());

      run.SetFinishTime(race.GetParticipant(1), new TimeSpan(8, 1, 0));
      Assert.AreEqual(1, run.GetResultList().Count);
      Assert.AreEqual(1U, run.GetResultList()[0].StartNumber);
      Assert.AreEqual(0, run.GetOnTrackList().Count);
      Assert.IsNull(eventTesterOnTrack.HasFiredAdd());
      Assert.AreEqual(1U, eventTesterOnTrack.HasFiredRemove().StartNumber);
      Assert.AreEqual(1, run.GetInFinishList().Count);
      Assert.AreEqual(1U, eventTesterInFinish.HasFiredAdd().StartNumber);
      Assert.IsNull(eventTesterInFinish.HasFiredRemove());

      // Scenario B: Runtime
      run.SetRunTime(race.GetParticipant(2), new TimeSpan(0, 2, 0));
      Assert.AreEqual(2, run.GetResultList().Count);
      Assert.AreEqual(1U, run.GetResultList()[0].StartNumber);
      Assert.AreEqual(2U, run.GetResultList()[1].StartNumber);
      Assert.AreEqual(0, run.GetOnTrackList().Count);
      Assert.AreEqual(2, run.GetInFinishList().Count);

      Assert.IsNull(eventTesterOnTrack.HasFiredAdd());
      Assert.IsNull(eventTesterOnTrack.HasFiredRemove());
      Assert.AreEqual(2U, eventTesterInFinish.HasFiredAdd().StartNumber);
      Assert.IsNull(eventTesterInFinish.HasFiredRemove());
    }


    /// <summary>
    /// Special handling of ResultCode in case a new time arrives
    /// </summary>
    [TestMethod]
    public void RaceRun_Timing_SpecialHandling_ResultCode()
    {
      TestDataGenerator tg = new TestDataGenerator();

      tg.createRaceParticipants(2);

      var race = tg.Model.GetRace(0);
      var run = race.GetRun(0);

      // Initially, there aren't any results
      Assert.AreEqual(0, run.GetResultList().Count);
      Assert.AreEqual(0, run.GetOnTrackList().Count);
      Assert.IsFalse(run.IsOrWasOnTrack(race.GetParticipant(1)));
      Assert.IsFalse(run.HasResults());
      Assert.IsFalse(RaceRunUtil.IsComplete(run));
      Assert.IsFalse(run.IsComplete);

      // NiZ
      run.SetStartTime(race.GetParticipant(1), new TimeSpan(8, 0, 0));
      Assert.AreEqual(1, run.GetResultList().Count);
      Assert.AreEqual(1U, run.GetResultList()[0].StartNumber);
      Assert.AreEqual(1, run.GetOnTrackList().Count);
      Assert.AreEqual(1U, run.GetOnTrackList()[0].StartNumber);
      Assert.IsFalse(RaceRunUtil.IsComplete(run));
      Assert.IsFalse(run.IsComplete);

      run.SetResultCode(race.GetParticipant(1), RunResult.EResultCode.NiZ);
      Assert.AreEqual(1, run.GetResultList().Count);
      Assert.AreEqual(1U, run.GetResultList()[0].StartNumber);
      Assert.AreEqual(0, run.GetOnTrackList().Count);
      Assert.IsFalse(RaceRunUtil.IsComplete(run));
      Assert.IsFalse(run.IsComplete);

      // ... and came later to the finish
      Assert.AreEqual(RunResult.EResultCode.NiZ, run.GetResultList().FirstOrDefault(p => p.StartNumber == 1).ResultCode);
      run.SetFinishTime(race.GetParticipant(1), new TimeSpan(8, 1, 0));
      Assert.AreEqual(RunResult.EResultCode.Normal, run.GetResultList().FirstOrDefault(p => p.StartNumber == 1).ResultCode);
      // Set NiZ again for later test
      run.SetResultCode(race.GetParticipant(1), RunResult.EResultCode.NiZ);
      Assert.AreEqual(RunResult.EResultCode.NiZ, run.GetResultList().FirstOrDefault(p => p.StartNumber == 1).ResultCode);
      Assert.IsFalse(RaceRunUtil.IsComplete(run));
      Assert.IsFalse(run.IsComplete);


      // NaS
      run.SetResultCode(race.GetParticipant(2), RunResult.EResultCode.NaS);
      Assert.AreEqual(2, run.GetResultList().Count);
      Assert.AreEqual(1U, run.GetResultList()[0].StartNumber);
      Assert.AreEqual(2U, run.GetResultList()[1].StartNumber);
      Assert.AreEqual(0, run.GetOnTrackList().Count);
      Assert.IsTrue(RaceRunUtil.IsComplete(run));
      Assert.IsTrue(run.IsComplete);


      // Special handling: Participant is allowed to restart and gets a new time => ResultCode shall be deleted
      Assert.AreEqual(RunResult.EResultCode.NiZ, run.GetResultList().FirstOrDefault(p => p.StartNumber == 1).ResultCode);
      run.SetStartTime(race.GetParticipant(1), new TimeSpan(9, 0, 0));
      Assert.IsNotNull(run.GetResultList().FirstOrDefault(p => p.StartNumber == 1));
      Assert.AreEqual(RunResult.EResultCode.Normal, run.GetResultList().FirstOrDefault(p => p.StartNumber == 1).ResultCode);
      Assert.IsNotNull(run.GetOnTrackList().FirstOrDefault(p => p.StartNumber == 1));
      Assert.IsFalse(RaceRunUtil.IsComplete(run));
      Assert.IsFalse(run.IsComplete);

      run.SetFinishTime(race.GetParticipant(1), new TimeSpan(9, 1, 0));
      Assert.IsNotNull(run.GetResultList().FirstOrDefault(p => p.StartNumber == 1));
      Assert.IsNull(run.GetOnTrackList().FirstOrDefault(p => p.StartNumber == 1));
      Assert.IsTrue(RaceRunUtil.IsComplete(run));
      Assert.IsTrue(run.IsComplete);

      Assert.AreEqual(RunResult.EResultCode.NaS, run.GetResultList().FirstOrDefault(p => p.StartNumber == 2).ResultCode);
      run.SetRunTime(race.GetParticipant(2), new TimeSpan(0, 1, 0));
      Assert.AreEqual(RunResult.EResultCode.Normal, run.GetResultList().FirstOrDefault(p => p.StartNumber == 2).ResultCode);
      Assert.IsTrue(RaceRunUtil.IsComplete(run));
      Assert.IsTrue(run.IsComplete);
    }


    /// <summary>
    /// A manually entered time lifts NaS, NiZ and DIS including the disqualify text and notifies the UI about it
    /// </summary>
    [TestMethod]
    public void RaceRun_Timing_ManualTimeResetsResultCode()
    {
      TestDataGenerator tg = new TestDataGenerator();
      tg.createRaceParticipants(3);

      var race = tg.Model.GetRace(0);
      var run = race.GetRun(0);

      void check(RaceParticipant participant, Action<RaceParticipant> enterTime)
      {
        run.SetResultCode(participant, RunResult.EResultCode.DIS, "Tor 5");
        var rr = run.GetRunResult(participant);
        var changedProperties = new List<string>();
        rr.PropertyChanged += (o, e) => changedProperties.Add(e.PropertyName);

        enterTime(participant);

        Assert.AreEqual(RunResult.EResultCode.Normal, rr.ResultCode);
        Assert.IsNull(rr.DisqualText);
        Assert.IsNotNull(rr.Runtime);
        CollectionAssert.Contains(changedProperties, nameof(RunResult.ResultCode));
        CollectionAssert.Contains(changedProperties, nameof(RunResult.DisqualText));
        Assert.IsNotNull(run.GetInFinishList().FirstOrDefault(r => r.Participant == participant));
      }

      check(race.GetParticipant(1), p => run.SetRunTime(p, new TimeSpan(0, 1, 0)));
      check(race.GetParticipant(2), p => run.SetStartFinishTime(p, new TimeSpan(8, 0, 0), new TimeSpan(8, 1, 0)));
      check(race.GetParticipant(3), p => { run.SetStartTime(p, new TimeSpan(8, 0, 0)); run.SetFinishTime(p, new TimeSpan(8, 1, 0)); });
    }


    /// <summary>
    /// Tests RaceRun with some sample scenarios.
    /// Main focus are the lists:
    /// - GetResultList()
    /// - GetOnTrackList()
    /// - RaceRunUtil.IsComplete()
    /// </summary>
    [TestMethod]
    public void RaceRun_RunResult()
    {
      TestDataGenerator tg = new TestDataGenerator();

      tg.createRaceParticipants(5);

      var race = tg.Model.GetRace(0);
      var run = race.GetRun(0);

      // Initially, there aren't any results
      Assert.AreEqual(0, run.GetResultList().Count);
      Assert.IsFalse(run.IsOrWasOnTrack(race.GetParticipant(1)));
      Assert.IsFalse(run.HasResults());
      Assert.IsFalse(RaceRunUtil.IsComplete(run));
      Assert.IsFalse(run.IsComplete);

      run.SetStartTime(race.GetParticipant(1), new TimeSpan(8, 0, 0));
      Assert.AreEqual(1, run.GetResultList().Count);
      Assert.AreEqual(1U, run.GetOnTrackList()[0].StartNumber);

      Assert.IsFalse(run.HasResults());
      Assert.IsFalse(RaceRunUtil.IsComplete(run));
      Assert.IsFalse(run.IsComplete);

      run.SetFinishTime(race.GetParticipant(1), new TimeSpan(8, 1, 1));
      Assert.AreEqual(1, run.GetResultList().Count);
      Assert.AreEqual(0, run.GetOnTrackList().Count);
      Assert.IsFalse(RaceRunUtil.IsComplete(run));
      Assert.IsFalse(run.IsComplete);

      run.SetFinishTime(race.GetParticipant(1), null);
      Assert.AreEqual(1, run.GetResultList().Count);
      Assert.AreEqual(1U, run.GetOnTrackList()[0].StartNumber);
      Assert.IsFalse(RaceRunUtil.IsComplete(run));
      Assert.IsFalse(run.IsComplete);

      run.SetFinishTime(race.GetParticipant(1), new TimeSpan(8, 1, 1));
      Assert.AreEqual(1, run.GetResultList().Count);
      Assert.AreEqual(new TimeSpan(0, 1, 1), run.GetResultList()[0].Runtime);
      Assert.AreEqual(0, run.GetOnTrackList().Count);
      Assert.IsTrue(run.IsOrWasOnTrack(race.GetParticipant(1)));
      Assert.IsFalse(RaceRunUtil.IsComplete(run));
      Assert.IsFalse(run.IsComplete);

      Assert.IsFalse(run.IsOrWasOnTrack(race.GetParticipant(2)));
      run.SetStartFinishTime(race.GetParticipant(2), new TimeSpan(8, 2, 0), new TimeSpan(8, 3, 2));
      Assert.AreEqual(2, run.GetResultList().Count);
      Assert.AreEqual(new TimeSpan(0, 1, 2), run.GetResultList()[1].Runtime);
      Assert.AreEqual(0, run.GetOnTrackList().Count);
      Assert.IsTrue(run.IsOrWasOnTrack(race.GetParticipant(2)));
      Assert.IsFalse(RaceRunUtil.IsComplete(run));
      Assert.IsFalse(run.IsComplete);


      run.SetRunTime(race.GetParticipant(3), new TimeSpan(0, 1, 3));
      Assert.AreEqual(3, run.GetResultList().Count);
      Assert.AreEqual(new TimeSpan(0, 1, 3), run.GetResultList()[2].Runtime);
      Assert.AreEqual(0, run.GetOnTrackList().Count);
      Assert.IsFalse(RaceRunUtil.IsComplete(run));
      Assert.IsFalse(RaceRunUtil.IsComplete(run));
      Assert.IsFalse(run.IsComplete);


      run.SetResultCode(race.GetParticipant(4), RunResult.EResultCode.NaS);
      Assert.AreEqual(4, run.GetResultList().Count);
      Assert.AreEqual(null, run.GetResultList()[3].Runtime);
      Assert.AreEqual(RunResult.EResultCode.NaS, run.GetResultList()[3].ResultCode);
      Assert.AreEqual(0, run.GetOnTrackList().Count);
      Assert.IsFalse(RaceRunUtil.IsComplete(run));
      Assert.IsFalse(run.IsComplete);

      run.SetResultCode(race.GetParticipant(5), RunResult.EResultCode.DIS, "Tor 5");
      Assert.AreEqual(5, run.GetResultList().Count);
      Assert.AreEqual(null, run.GetResultList()[4].Runtime);
      Assert.AreEqual(RunResult.EResultCode.DIS, run.GetResultList()[4].ResultCode);
      Assert.AreEqual("Tor 5", run.GetResultList()[4].DisqualText);
      Assert.AreEqual(0, run.GetOnTrackList().Count);
      Assert.IsTrue(RaceRunUtil.IsComplete(run));
      Assert.IsTrue(run.IsComplete);


      var tmp1 = run.DeleteRunResult(race.GetParticipant(1));
      Assert.AreEqual(1U, tmp1.StartNumber);
      Assert.AreEqual(4, run.GetResultList().Count);
      Assert.AreNotEqual(1U, run.GetResultList()[0].StartNumber);
      Assert.AreEqual(2U, run.GetResultList()[0].StartNumber);
      Assert.IsFalse(RaceRunUtil.IsComplete(run));
      Assert.IsFalse(run.IsComplete);


      Assert.IsTrue(run.HasResults());
      run.DeleteRunResults();
      Assert.IsFalse(run.HasResults());
      Assert.AreEqual(0, run.GetResultList().Count);
      Assert.IsFalse(RaceRunUtil.IsComplete(run));
      Assert.IsFalse(run.IsComplete);
    }



    /// <summary>
    /// Tests Race.IsComplete and RaceRun.IsComplete
    /// with an scenario where the 2nd run has reduced participants
    /// because of not qualified for 2nd run.
    /// </summary>
    [TestMethod]
    public void RaceRun_IsComplete_ParticipantNotInStartlist()
    {
      TestDataGenerator tg = new TestDataGenerator();

      var race = tg.Model.GetRace(0);
      var run1 = race.GetRun(0);
      var run2 = race.GetRun(1);

      var frslVP = new FirstRunStartListViewProvider();
      frslVP.Init(race.GetParticipants());
      run1.SetStartListProvider(frslVP);

      var rVP = new RaceRunResultViewProvider();
      rVP.Init(run1, tg.Model);
      run1.SetResultViewProvider(rVP);

      var srslVP = new BasedOnResultsFirstRunStartListViewProvider(0, false);
      srslVP.Init(run1);
      run2.SetStartListProvider(srslVP);

      tg.createRaceParticipants(2);

      Assert.IsFalse(run1.IsComplete);
      //Assert.IsFalse(run2.IsComplete);

      // Run 1
      run1.SetRunTime(race.GetParticipant(1), new TimeSpan(0, 0, 0, 10, 0));
      Assert.IsFalse(run1.IsComplete);
      run1.SetResultCode(race.GetParticipant(2), RunResult.EResultCode.NaS);
      Assert.IsTrue(run1.IsComplete);

      // Run 2
      Assert.IsFalse(RaceRunUtil.IsComplete(run2));
      Assert.IsFalse(run2.IsComplete);
      run2.SetRunTime(race.GetParticipant(1), new TimeSpan(0, 0, 0, 10, 0));
      Assert.IsTrue(run2.IsComplete);
    }


    [TestMethod]
    public void Race_IsComplete()
    {
      TestDataGenerator tg = new TestDataGenerator();
      Race race = tg.Model.GetRace(0);
      RaceRun rr1 = race.GetRun(0);
      RaceRun rr2 = race.GetRun(1);

      Assert.IsFalse(rr1.IsComplete);

      tg.createRaceParticipants(1);

      Assert.IsFalse(rr1.IsComplete);
      Assert.IsFalse(rr2.IsComplete);
      Assert.IsFalse(race.IsComplete);

      rr1.SetRunTime(race.GetParticipant(1), new TimeSpan(0, 1, 0));
      Assert.IsTrue(rr1.IsComplete);
      Assert.IsFalse(rr2.IsComplete);
      Assert.IsFalse(race.IsComplete);

      rr2.SetRunTime(race.GetParticipant(1), new TimeSpan(0, 1, 0));
      Assert.IsTrue(rr1.IsComplete);
      Assert.IsTrue(rr2.IsComplete);
      Assert.IsTrue(race.IsComplete);

      rr2.DeleteRunResults();
      Assert.IsTrue(rr1.IsComplete);
      Assert.IsFalse(rr2.IsComplete);
      Assert.IsFalse(race.IsComplete);
    }


    [TestMethod]
    public void Race_IsConsistent()
    {
      TestDataGenerator tg = new TestDataGenerator();
      Race race = tg.Model.GetRace(0);

      // Empty race
      Assert.IsTrue(RaceUtil.IsConsistent(race));
      Assert.IsTrue(race.IsConsistent);

      // 1 Participant, no startnumber
      var rp1 = tg.createRaceParticipant();
      Assert.IsTrue(RaceUtil.IsConsistent(race));
      Assert.IsTrue(race.IsConsistent);
      rp1.StartNumber = 0;
      Assert.IsFalse(RaceUtil.IsConsistent(race));
      Assert.IsFalse(race.IsConsistent);

      // 2 Participants, no startnumber
      var rp2 = tg.createRaceParticipant();
      Assert.IsFalse(RaceUtil.IsConsistent(race));
      Assert.IsFalse(race.IsConsistent);
      rp2.StartNumber = 0;
      Assert.IsFalse(RaceUtil.IsConsistent(race));
      Assert.IsFalse(race.IsConsistent);

      // 2 Participants, same startnumber
      rp1.StartNumber = 1U;
      rp2.StartNumber = 1U;
      Assert.IsFalse(RaceUtil.IsConsistent(race));
      Assert.IsFalse(race.IsConsistent);

      // 2 Participants, different startnumber
      rp2.StartNumber = 2U;
      Assert.IsTrue(RaceUtil.IsConsistent(race));
      Assert.IsTrue(race.IsConsistent);
    }


    [TestMethod]
    public void ClubTeams_AssignmentAndRepeat()
    {
      var dm = new AppDataModel(new DummyDataBase(".", false));
      var group = new TeamGroup("1", "Gruppe", 1);
      var existingTeam = new Team("1", group, "SC Nord", 3);
      var manualTeam = new Team("2", null, "Gemischtes Team", 5);
      dm.GetTeamGroups().Add(group);
      dm.GetTeams().Add(existingTeam);
      dm.GetTeams().Add(manualTeam);

      var north = new Participant { Club = " sc NORD " };
      var south1 = new Participant { Club = "SC Süd" };
      var south2 = new Participant { Club = " sc süd " };
      var manual = new Participant { Club = "SC Nord", Team = manualTeam };
      var noClub = new Participant { Club = "  " };
      var noClubWithTeam = new Participant { Team = manualTeam };
      foreach (var p in new[] { north, south1, south2, manual, noClub, noClubWithTeam })
        dm.GetParticipants().Add(p);

      var first = ClubTeamAssignment.Apply(dm, false);
      Assert.AreEqual(1, first.CreatedTeams);
      Assert.AreEqual(3, first.AssignedParticipants);
      Assert.AreEqual(1, first.KeptAssignments);
      Assert.AreEqual(2, first.WithoutClub);
      Assert.AreEqual(0, first.ReassignedParticipants);
      Assert.AreEqual(3, dm.GetTeams().Count);
      Assert.AreSame(existingTeam, north.Team);
      Assert.AreSame(group, north.Team.Group);
      Assert.AreSame(south1.Team, south2.Team);
      Assert.AreEqual("SC Süd", south1.Team.Name);
      Assert.IsNull(south1.Team.Group);
      Assert.AreEqual(6U, south1.Team.SortPos);
      Assert.AreSame(manualTeam, manual.Team);
      Assert.IsNull(noClub.Team);
      Assert.AreSame(manualTeam, noClubWithTeam.Team);
      Assert.AreEqual(" sc NORD ", north.Club);

      var late = new Participant { Club = "SC SÜD" };
      dm.GetParticipants().Add(late);
      var repeat = ClubTeamAssignment.Apply(dm, false);
      Assert.AreEqual(0, repeat.CreatedTeams);
      Assert.AreEqual(1, repeat.AssignedParticipants);
      Assert.AreEqual(3, repeat.AlreadyAssigned);
      Assert.AreSame(south1.Team, late.Team);

      var overwrite = ClubTeamAssignment.Apply(dm, true);
      Assert.AreEqual(0, overwrite.CreatedTeams);
      Assert.AreEqual(1, overwrite.ReassignedParticipants);
      Assert.AreSame(existingTeam, manual.Team);
      Assert.AreSame(manualTeam, noClubWithTeam.Team);
      Assert.AreEqual(3, dm.GetTeams().Count);
      Assert.AreSame(manualTeam, dm.GetTeams()[1]);

      var unchanged = ClubTeamAssignment.Apply(dm, true);
      Assert.AreEqual(0, unchanged.CreatedTeams);
      Assert.AreEqual(0, unchanged.AssignedParticipants);
      Assert.AreEqual(0, unchanged.ReassignedParticipants);
      Assert.AreEqual(5, unchanged.AlreadyAssigned);
      dm.Close();
    }


    [TestMethod]
    public void ClubTeams_AmbiguousNamesAndEmptyModel()
    {
      var dm = new AppDataModel(new DummyDataBase(".", false));
      Assert.AreEqual(0, ClubTeamAssignment.Apply(dm, false).CreatedTeams);

      var duplicate1 = new Team("1", null, "SC Doppel", 1);
      var duplicate2 = new Team("2", null, "sc doppel ", 2);
      dm.GetTeams().Add(duplicate1);
      dm.GetTeams().Add(duplicate2);
      var participant = new Participant { Club = "SC Doppel" };
      var assigned = new Participant { Club = "SC Doppel", Team = duplicate2 };
      var other = new Participant { Club = "SC Neu" };
      dm.GetParticipants().Add(participant);
      dm.GetParticipants().Add(assigned);
      dm.GetParticipants().Add(other);

      var result = ClubTeamAssignment.Apply(dm, true);
      Assert.AreEqual(1, result.AmbiguousClubs.Count);
      Assert.AreEqual("SC Doppel", result.AmbiguousClubs[0]);
      Assert.AreEqual(2, result.AmbiguousParticipants);
      Assert.IsNull(participant.Team);
      Assert.AreSame(duplicate2, assigned.Team);
      Assert.AreEqual(1, result.CreatedTeams);
      Assert.AreEqual(1, result.AssignedParticipants);
      Assert.AreEqual("SC Neu", other.Team.Name);
      Assert.AreEqual(3, dm.GetTeams().Count);
      dm.Close();
    }


    [TestMethod]
    [DeploymentItem(@"TestDataBases\TestDB_Empty.mdb")]
    public void ClubTeams_PersistAfterReopen()
    {
      string path = TestUtilities.CreateWorkingFileFrom(testContextInstance.TestDeploymentDir, @"TestDB_Empty.mdb");
      var db = new Database();
      db.Connect(path);
      var dm = new AppDataModel(db);
      var existing = dm.GetTeams().First();
      int oldCount = dm.GetTeams().Count;
      var p1 = new Participant { Name = "Vereinstest A", Firstname = "Anna", Club = "Verein RH Test", Year = 2010 };
      var p2 = new Participant { Name = "Vereinstest B", Firstname = "Berta", Club = "verein rh test", Year = 2011, Team = existing };
      var p3 = new Participant { Name = "Vereinstest C", Firstname = "Clara", Club = existing.Name, Year = 2012 };
      dm.GetParticipants().Add(p1);
      dm.GetParticipants().Add(p2);
      dm.GetParticipants().Add(p3);

      ClubTeamAssignment.Apply(dm, true);
      string newTeamId = p1.Team.Id;
      string existingId = existing.Id;
      Assert.IsFalse(string.IsNullOrEmpty(newTeamId));
      Assert.AreSame(p1.Team, p2.Team);
      Assert.AreSame(existing, p3.Team);
      dm.Close();

      db = new Database();
      db.Connect(path);
      dm = new AppDataModel(db);
      try
      {
        Assert.AreEqual(oldCount + 1, dm.GetTeams().Count);
        var reloaded = dm.GetTeams().Single(t => t.Id == newTeamId);
        Assert.AreEqual("Verein RH Test", reloaded.Name);
        Assert.IsNull(reloaded.Group);
        Assert.AreSame(reloaded, dm.GetParticipants().Single(p => p.Name == "Vereinstest A").Team);
        Assert.AreSame(reloaded, dm.GetParticipants().Single(p => p.Name == "Vereinstest B").Team);
        Assert.AreEqual(existingId, dm.GetParticipants().Single(p => p.Name == "Vereinstest C").Team.Id);
        Assert.AreEqual(0, ClubTeamAssignment.Apply(dm, true).CreatedTeams);
      }
      finally
      {
        dm.Close();
      }
    }


    /// <summary>
    /// Tests:
    /// - AddRaceRun() and DeleteRaceRun()
    /// - PreviousRun()
    /// </summary>
    [TestMethod]
    public void Race_ManageRun()
    {
      TestDataGenerator tg = new TestDataGenerator();

      var dm = new AppDataModel(new DummyDataBase(".", false)); // Create empty model

      Assert.AreEqual(0, dm.GetRaces().Count);

      dm.AddRace(new Race.RaceProperties { RaceType = Race.ERaceType.GiantSlalom, Runs = 1 });

      Assert.AreEqual(1, dm.GetRaces().Count);

      Race race = dm.GetRace(0);
      Assert.AreEqual(1, race.GetMaxRun());

      Assert.IsNull(race.GetPreviousRun(null));
      Assert.IsNull(race.GetPreviousRun(race.GetRun(0)));

      race.AddRaceRun();
      Assert.AreEqual(2, race.GetMaxRun());

      Assert.IsNull(race.GetPreviousRun(null));
      Assert.IsNull(race.GetPreviousRun(race.GetRun(0)));
      Assert.AreEqual(race.GetRun(0), race.GetPreviousRun(race.GetRun(1)));

      race.DeleteRaceRun();
      Assert.AreEqual(1, race.GetMaxRun());

      race.UpdateNumberOfRuns(3);
      Assert.AreEqual(3, race.GetMaxRun());

      Assert.IsNull(race.GetPreviousRun(null));
      Assert.IsNull(race.GetPreviousRun(race.GetRun(0)));
      Assert.AreEqual(race.GetRun(0), race.GetPreviousRun(race.GetRun(1)));
      Assert.AreEqual(race.GetRun(1), race.GetPreviousRun(race.GetRun(2)));

      race.UpdateNumberOfRuns(2);
      Assert.AreEqual(2, race.GetMaxRun());

      Assert.IsNull(race.GetPreviousRun(null));
      Assert.IsNull(race.GetPreviousRun(race.GetRun(0)));
      Assert.AreEqual(race.GetRun(0), race.GetPreviousRun(race.GetRun(1)));
    }


    /// <summary>
    /// Removing and adding a run shall preserve any run data (RunResult) which has been stored in the DB
    /// </summary>
    [TestMethod]
    [DeploymentItem(@"TestDataBases\TestDB_LessParticipants_MultipleRaces.mdb")]
    public void Race_ManageRun_DataHandling()
    {
      string dbFilename = TestUtilities.CreateWorkingFileFrom(testContextInstance.TestDeploymentDir, @"TestDB_LessParticipants_MultipleRaces.mdb");
      RaceHorologyLib.Database db = new RaceHorologyLib.Database();
      db.Connect(dbFilename);

      AppDataModel dm = new AppDataModel(db);
      var race = dm.GetRaces().FirstOrDefault(r => r.RaceType == Race.ERaceType.GiantSlalom);

      // Check correct initial assumptions
      Assert.AreEqual(4, dm.GetRaces().Count);
      Assert.AreEqual(2, race.GetMaxRun());

      RaceParticipant p1 = race.GetParticipant(1);
      Assert.AreEqual(new TimeSpan(0, 0, 0, 22, 850), race.GetRun(0).GetRunResult(p1).GetRunTime());
      Assert.AreEqual(new TimeSpan(0, 0, 0, 21, 950), race.GetRun(1).GetRunResult(p1).GetRunTime());

      race.DeleteRaceRun();
      Assert.AreEqual(1, race.GetMaxRun());
      Assert.AreEqual(new TimeSpan(0, 0, 0, 22, 850), race.GetRun(0).GetRunResult(p1).GetRunTime());


      race.AddRaceRun();
      Assert.AreEqual(2, race.GetMaxRun());
      Assert.AreEqual(new TimeSpan(0, 0, 0, 22, 850), race.GetRun(0).GetRunResult(p1).GetRunTime());
      Assert.AreEqual(new TimeSpan(0, 0, 0, 21, 950), race.GetRun(1).GetRunResult(p1).GetRunTime());


      // Perform Modification and Check again
      race.GetRun(1).SetRunTime(p1, new TimeSpan(0, 0, 0, 10, 110));
      Assert.AreEqual(new TimeSpan(0, 0, 0, 10, 110), race.GetRun(1).GetRunResult(p1).GetRunTime());

      race.DeleteRaceRun();
      Assert.AreEqual(1, race.GetMaxRun());
      Assert.AreEqual(new TimeSpan(0, 0, 0, 22, 850), race.GetRun(0).GetRunResult(p1).GetRunTime());

      race.AddRaceRun();
      Assert.AreEqual(2, race.GetMaxRun());
      Assert.AreEqual(new TimeSpan(0, 0, 0, 22, 850), race.GetRun(0).GetRunResult(p1).GetRunTime());
      Assert.AreEqual(new TimeSpan(0, 0, 0, 10, 110), race.GetRun(1).GetRunResult(p1).GetRunTime());

      //race.UpdateNumberOfRuns(3);
      //Assert.AreEqual(3, race.GetMaxRun());

      //race.UpdateNumberOfRuns(2);
      //Assert.AreEqual(2, race.GetMaxRun());
    }


    [TestMethod]
    public void AdditionalRaceProperties_Person_Equals()
    {
      var p1 = new AdditionalRaceProperties.Person { Name = "Name 1", Club = "Club 1" };
      var p2 = new AdditionalRaceProperties.Person { Name = "Name 1", Club = "Club 1" };

      Assert.IsTrue(AdditionalRaceProperties.Person.Equals(p1, p1));
      Assert.IsTrue(AdditionalRaceProperties.Person.Equals(p1, p2));
      Assert.IsTrue(AdditionalRaceProperties.Person.Equals(p2, p1));
      Assert.IsFalse(AdditionalRaceProperties.Person.Equals(p1, null));

      p2.Name = "Name 2";
      Assert.IsFalse(AdditionalRaceProperties.Person.Equals(p1, p2));
      p2.Name = "Name 1";
      Assert.IsTrue(AdditionalRaceProperties.Person.Equals(p1, p2));

      p2.Club = "Club 2";
      Assert.IsFalse(AdditionalRaceProperties.Person.Equals(p1, p2));
      p2.Club = "Club 1";
      Assert.IsTrue(AdditionalRaceProperties.Person.Equals(p1, p2));
    }

    [TestMethod]
    public void AdditionalRaceProperties_RaceRunProperties_Equals()
    {
      var cs1 = new AdditionalRaceProperties.Person { Name = "NameCS 1", Club = "Club 1" };
      var p1 = new AdditionalRaceProperties.Person { Name = "Name 1", Club = "Club 1" };
      var p2 = new AdditionalRaceProperties.Person { Name = "Name 2", Club = "Club 2" };
      var p3 = new AdditionalRaceProperties.Person { Name = "Name 3", Club = "Club 3" };

      var rrp1 = new AdditionalRaceProperties.RaceRunProperties
      {
        CoarseSetter = cs1,
        Forerunner1 = p1,
        Forerunner2 = p2,
        Forerunner3 = p3,
        Gates = 10,
        Turns = 9,
        StartTime = "10:00"
      };
      var rrp2 = new AdditionalRaceProperties.RaceRunProperties
      {
        CoarseSetter = cs1,
        Forerunner1 = p1,
        Forerunner2 = p2,
        Forerunner3 = p3,
        Gates = 10,
        Turns = 9,
        StartTime = "10:00"
      };

      Assert.IsTrue(AdditionalRaceProperties.RaceRunProperties.Equals(rrp1, rrp1));
      Assert.IsTrue(AdditionalRaceProperties.RaceRunProperties.Equals(rrp1, rrp2));
      Assert.IsTrue(AdditionalRaceProperties.RaceRunProperties.Equals(rrp2, rrp1));

      Assert.IsFalse(AdditionalRaceProperties.RaceRunProperties.Equals(null, rrp1));
      Assert.IsFalse(AdditionalRaceProperties.RaceRunProperties.Equals(rrp1, null));
      Assert.IsTrue(AdditionalRaceProperties.RaceRunProperties.Equals(null, null));

      rrp1.CoarseSetter = p1;
      Assert.IsFalse(AdditionalRaceProperties.RaceRunProperties.Equals(rrp1, rrp2));
      rrp1.CoarseSetter = cs1;
      Assert.IsTrue(AdditionalRaceProperties.RaceRunProperties.Equals(rrp1, rrp2));

      rrp1.Forerunner1 = cs1;
      rrp1.Forerunner2 = cs1;
      rrp1.Forerunner3 = cs1;
      Assert.IsFalse(AdditionalRaceProperties.RaceRunProperties.Equals(rrp1, rrp2));
      rrp1.Forerunner1 = p1;
      Assert.IsFalse(AdditionalRaceProperties.RaceRunProperties.Equals(rrp1, rrp2));
      rrp1.Forerunner2 = p2;
      Assert.IsFalse(AdditionalRaceProperties.RaceRunProperties.Equals(rrp1, rrp2));
      rrp1.Forerunner3 = p3;
      Assert.IsTrue(AdditionalRaceProperties.RaceRunProperties.Equals(rrp1, rrp2));

      rrp1.Gates = 9;
      Assert.IsFalse(AdditionalRaceProperties.RaceRunProperties.Equals(rrp1, rrp2));
      rrp1.Turns = 8;
      Assert.IsFalse(AdditionalRaceProperties.RaceRunProperties.Equals(rrp1, rrp2));
      rrp1.Gates = 10;
      Assert.IsFalse(AdditionalRaceProperties.RaceRunProperties.Equals(rrp1, rrp2));
      rrp1.Turns = 9;
      Assert.IsTrue(AdditionalRaceProperties.RaceRunProperties.Equals(rrp1, rrp2));

      rrp1.StartTime = "11:00";
      Assert.IsFalse(AdditionalRaceProperties.RaceRunProperties.Equals(rrp1, rrp2));
      rrp1.StartTime = "10:00";
      Assert.IsTrue(AdditionalRaceProperties.RaceRunProperties.Equals(rrp1, rrp2));
    }


    [TestMethod]
    public void Equals()
    {
      var cs1 = new AdditionalRaceProperties.Person { Name = "NameCS 1", Club = "Club 1" };
      var p1 = new AdditionalRaceProperties.Person { Name = "Name 1", Club = "Club 1" };
      var p2 = new AdditionalRaceProperties.Person { Name = "Name 2", Club = "Club 2" };
      var p3 = new AdditionalRaceProperties.Person { Name = "Name 3", Club = "Club 3" };

      var rrp1 = new AdditionalRaceProperties.RaceRunProperties
      {
        CoarseSetter = cs1,
        Forerunner1 = p1,
        Forerunner2 = p2,
        Forerunner3 = p3,
        Gates = 10,
        Turns = 9,
        StartTime = "10:00"
      };
      var rrp2 = rrp1.Copy();
      rrp2.StartTime = "11:00";

      AdditionalRaceProperties prop1 = new AdditionalRaceProperties
      {
        Location = "Location 1",
        RaceNumber = "RaceNumber 1",
        Description = "Description 1",

        DateStartList = new DateTime(2021, 01, 01),
        DateResultList = new DateTime(2021, 02, 01),

        Analyzer = new AdditionalRaceProperties.Person { Name = "Analyzer 1", Club = "Club 1" },
        Organizer = "Organizer 1",

        RaceReferee = new AdditionalRaceProperties.Person { Name = "RaceReferee 1", Club = "Club 1" },
        RaceManager = new AdditionalRaceProperties.Person { Name = "RaceManager 1", Club = "Club 1" },
        TrainerRepresentative = new AdditionalRaceProperties.Person { Name = "TrainerRepresentative 1", Club = "Club 1" },

        CoarseName = "CoarseName 1",
        CoarseLength = 100,
        CoarseHomologNo = "CoarseHomologNo 1",

        StartHeight = 1100,
        FinishHeight = 1000,

        RaceRun1 = rrp1,
        RaceRun2 = rrp2,

        Weather = "Weather 1",
        Snow = "Snow 1",
        TempStart = "TempStart 1",
        TempFinish = "TempFinish 1"
      };

      AdditionalRaceProperties prop2 = prop1.Copy();

      Assert.IsTrue(AdditionalRaceProperties.Equals(prop1, prop1));
      Assert.IsTrue(AdditionalRaceProperties.Equals(prop1, prop2));
      Assert.IsFalse(AdditionalRaceProperties.Equals(prop1, null));
      Assert.IsFalse(AdditionalRaceProperties.Equals(null, prop1));

      prop1.Location = "Location 2";
      prop1.RaceNumber = "RaceNumber 2";
      prop1.Description = "Description 2";
      prop1.DateStartList = new DateTime(2021, 01, 02);
      prop1.DateResultList = new DateTime(2021, 02, 02);
      prop1.Analyzer = new AdditionalRaceProperties.Person { Name = "Analyzer 2", Club = "Club 2" };
      prop1.Organizer = "Organizer 2";
      prop1.RaceReferee = new AdditionalRaceProperties.Person { Name = "RaceReferee 2", Club = "Club 2" };
      prop1.RaceManager = new AdditionalRaceProperties.Person { Name = "RaceManager 2", Club = "Club 2" };
      prop1.TrainerRepresentative = new AdditionalRaceProperties.Person { Name = "TrainerRepresentative 2", Club = "Club 2" };
      prop1.CoarseName = "CoarseName 2";
      prop1.CoarseLength = 200;
      prop1.CoarseHomologNo = "CoarseHomologNo 2";
      prop1.StartHeight = 2100;
      prop1.FinishHeight = 2000;
      prop1.RaceRun1 = rrp1;
      prop1.RaceRun2 = rrp2;
      prop1.Weather = "Weather 2";
      prop1.Snow = "Snow 2";
      prop1.TempStart = "TempStart 2";
      prop1.TempFinish = "TempFinish 2";

      prop1.Location = "Location 1";
      Assert.IsFalse(AdditionalRaceProperties.Equals(prop1, prop2));
      prop1.RaceNumber = "RaceNumber 1";
      Assert.IsFalse(AdditionalRaceProperties.Equals(prop1, prop2));
      prop1.Description = "Description 1";
      Assert.IsFalse(AdditionalRaceProperties.Equals(prop1, prop2));
      prop1.DateStartList = new DateTime(2021, 01, 01);
      Assert.IsFalse(AdditionalRaceProperties.Equals(prop1, prop2));
      prop1.DateResultList = new DateTime(2021, 02, 01);
      Assert.IsFalse(AdditionalRaceProperties.Equals(prop1, prop2));
      prop1.Analyzer.Name = "Analyzer 1";
      Assert.IsFalse(AdditionalRaceProperties.Equals(prop1, prop2));
      prop1.Analyzer.Club = "Club 1";
      Assert.IsFalse(AdditionalRaceProperties.Equals(prop1, prop2));
      prop1.Organizer = "Organizer 1";
      Assert.IsFalse(AdditionalRaceProperties.Equals(prop1, prop2));
      prop1.RaceReferee = new AdditionalRaceProperties.Person { Name = "RaceReferee 1", Club = "Club 1" };
      Assert.IsFalse(AdditionalRaceProperties.Equals(prop1, prop2));
      prop1.RaceManager = new AdditionalRaceProperties.Person { Name = "RaceManager 1", Club = "Club 1" };
      Assert.IsFalse(AdditionalRaceProperties.Equals(prop1, prop2));
      prop1.TrainerRepresentative = new AdditionalRaceProperties.Person { Name = "TrainerRepresentative 1", Club = "Club 1" };
      Assert.IsFalse(AdditionalRaceProperties.Equals(prop1, prop2));
      prop1.CoarseName = "CoarseName 1";
      Assert.IsFalse(AdditionalRaceProperties.Equals(prop1, prop2));
      prop1.CoarseLength = 100;
      Assert.IsFalse(AdditionalRaceProperties.Equals(prop1, prop2));
      prop1.CoarseHomologNo = "CoarseHomologNo 1";
      Assert.IsFalse(AdditionalRaceProperties.Equals(prop1, prop2));
      prop1.StartHeight = 1100;
      Assert.IsFalse(AdditionalRaceProperties.Equals(prop1, prop2));
      prop1.FinishHeight = 1000;
      Assert.IsFalse(AdditionalRaceProperties.Equals(prop1, prop2));
      prop1.RaceRun1 = rrp1;
      Assert.IsFalse(AdditionalRaceProperties.Equals(prop1, prop2));
      prop1.RaceRun2 = rrp2;
      Assert.IsFalse(AdditionalRaceProperties.Equals(prop1, prop2));
      prop1.Weather = "Weather 1";
      Assert.IsFalse(AdditionalRaceProperties.Equals(prop1, prop2));
      prop1.Snow = "Snow 1";
      Assert.IsFalse(AdditionalRaceProperties.Equals(prop1, prop2));
      prop1.TempStart = "TempStart 1";
      Assert.IsFalse(AdditionalRaceProperties.Equals(prop1, prop2));
      prop1.TempFinish = "TempFinish 1";
      Assert.IsTrue(AdditionalRaceProperties.Equals(prop1, prop2));
    }




    [TestMethod]
    public void TeamAssignment_NationAndSurname()
    {
      var tg = new TestDataGenerator();
      var dm = tg.Model;
      var a = tg.createParticipant(); a.Nation = " BAY "; a.Name = "Meier";
      var b = tg.createParticipant(); b.Nation = "bay"; b.Name = "Schmid";
      var c = tg.createParticipant(); c.Nation = "AUT"; c.Name = " meier ";
      ClubTeamAssignment.Apply(dm, true, TeamAssignmentSource.Nation);
      Assert.AreSame(a.Team, b.Team);
      Assert.AreNotSame(a.Team, c.Team);
      ClubTeamAssignment.Apply(dm, true, TeamAssignmentSource.Surname);
      Assert.AreEqual("Familie Meier", a.Team.Name);
      Assert.AreSame(a.Team, c.Team);
      Assert.AreNotSame(a.Team, b.Team);
    }

    [TestMethod]
    [DeploymentItem(@"TestDataBases\TestDB_Empty.mdb")]
    public void TeamSelectionAndGroup_PersistAfterReopen()
    {
      string path = TestUtilities.CreateWorkingFileFrom(testContextInstance.TestDeploymentDir, @"TestDB_Empty.mdb");
      var db = new Database();
      db.Connect(path);
      var dm = new AppDataModel(db);
      var race = dm.GetRaces().FirstOrDefault() ?? dm.AddRace(new Race.RaceProperties
        { RaceType = Race.ERaceType.GiantSlalom, Runs = 1 });
      var raceType = race.RaceType;
      var group = new TeamGroup(null, "Alt", 999);
      dm.GetTeamGroups().Add(group);
      group.Name = "Geändert";
      var team = new Team(null, group, "Test Team", 999);
      dm.GetTeams().Add(team);
      var person = new Participant { Name = "Auswahltest", Firstname = "RH", Team = team, Year = 2010 };
      dm.GetParticipants().Add(person);
      var participant = race.AddParticipant(person);
      participant.StartNumber = 999;
      var id = person.Id;
      var groupId = group.Id;
      var cfg = new TeamRaceResultConfig { Modus = PointOrTime.Time, NumberOfMembersMax = 1 };
      using (var vp = new TeamRaceResultViewProvider(cfg))
      {
        vp.Init(race, dm);
        var member = vp.GetView().SourceCollection.OfType<TeamParticipantItem>().Single(p => p.Participant.Id == id);
        member.ConsiderOverride = false;
      }
      dm.Close();

      db = new Database();
      db.Connect(path);
      dm = new AppDataModel(db);
      try
      {
        Assert.AreEqual("Geändert", dm.GetTeamGroups().Single(g => g.Id == groupId).Name);
        race = dm.GetRaces().Single(r => r.RaceType == raceType);
        using (var vp = new TeamRaceResultViewProvider(cfg))
        {
          vp.Init(race, dm);
          var member = vp.GetView().SourceCollection.OfType<TeamParticipantItem>().Single(p => p.Participant.Id == id);
          Assert.AreEqual((bool?)false, member.ConsiderOverride);
        }
      }
      finally { dm.Close(); }
    }


    [TestMethod]
    [DeploymentItem(@"TestDataBases\TestDB_Empty.mdb")]
    public void TeamSlots_AutoMinimumAndReopen()
    {
      string path = TestUtilities.CreateWorkingFileFrom(testContextInstance.TestDeploymentDir, @"TestDB_Empty.mdb");
      var db = new Database();
      db.Connect(path);
      var dm = new AppDataModel(db);
      var race = dm.GetRaces().FirstOrDefault() ?? dm.AddRace(new Race.RaceProperties
        { RaceType = Race.ERaceType.GiantSlalom, Runs = 1 });
      var original = dm.GetTeams().First();
      var a = new Participant { Name = "Slot-A", Firstname = "Test", Year = 2010, Club = "Slot-Test A", Nation = "TST", Team = original };
      var b = new Participant { Name = "Slot-B", Firstname = "Test", Year = 2010, Club = "Slot-Test A", Nation = "TST" };
      var c = new Participant { Name = "Slot-C", Firstname = "Test", Year = 2010, Club = "Slot-Test B" };
      var d = new Participant { Name = "Slot-D", Firstname = "Test", Year = 2010, Club = "Slot-Test B" }; // not registered
      foreach (var p in new[] { a, b, c, d })
      {
        dm.GetParticipants().Add(p);
        Assert.IsFalse(string.IsNullOrWhiteSpace(p.Id), "Participant must be stored before registration: " + p.Name);
      }
      race.AddParticipant(a, 1); race.AddParticipant(b, 2); race.AddParticipant(c, 3);
      var result = ClubTeamAssignment.Apply(dm, false, TeamAssignmentSource.Club, race, 2, 2);
      Assert.AreEqual(1, result.CreatedTeams);
      Assert.IsNull(dm.GetTeamAssignment(c, 2));
      Assert.IsFalse(dm.GetTeams(2).Any(t => t.Name == "Slot-Test B"));
      Assert.IsFalse(dm.GetTeams().Any(t => t.Name == "Slot-Test A"));
      var group = new TeamGroup(null, "RH-Gruppe", 1);
      dm.GetTeamGroups(2).Add(group);
      dm.GetTeamAssignment(a, 2).Group = group;
      Assert.IsFalse(dm.GetTeamGroups().Any(g => g.Name == "RH-Gruppe"));
      ClubTeamAssignment.Apply(dm, false, TeamAssignmentSource.Nation, race, 3, 2);
      string id2 = dm.GetTeamAssignment(a, 2).Id, id3 = dm.GetTeamAssignment(a, 3).Id;
      Assert.AreSame(original, a.Team);
      dm.Close();
      db = new Database(); db.Connect(path); dm = new AppDataModel(db);
      try
      {
        a = dm.GetParticipants().Single(p => p.Name == "Slot-A");
        b = dm.GetParticipants().Single(p => p.Name == "Slot-B");
        Assert.AreEqual(id2, dm.GetTeamAssignment(a, 2).Id);
        Assert.AreEqual(id3, dm.GetTeamAssignment(b, 3).Id);
        Assert.AreEqual(original.Id, a.Team.Id);
        Assert.AreEqual("RH-Gruppe", dm.GetTeamAssignment(a, 2).Group.Name);
        Assert.IsFalse(dm.GetTeams().Any(t => t.Name == "Slot-Test A" || t.Name == "Slot-VB"));
        dm.GetTeams(2).Remove(dm.GetTeamAssignment(a, 2));
        Assert.IsNull(dm.GetTeamAssignment(a, 2));
        Assert.AreEqual(id3, dm.GetTeamAssignment(a, 3).Id);
      }
      finally { dm.Close(); }
    }

    [TestMethod]
    public void TeamRegistryImport_AllSlots_AdditiveAndUnique()
    {
      var src = new TestDataGenerator();
      var dst = new TestDataGenerator();
      var a = src.createParticipant(cat: src.findCat('M'));
      var b = src.createParticipant(cat: src.findCat('M'));
      var c = src.createParticipant(cat: src.findCat('M'));
      var other = src.createParticipant(cat: src.findCat('M'));
      var x = dst.createParticipant(cat: dst.findCat('M'));
      var y = dst.createParticipant(cat: dst.findCat('M'));
      var z = dst.createParticipant(cat: dst.findCat('M'));
      var unrelated = dst.createParticipant(cat: dst.findCat('M'));
      foreach (var p in new[] { a, b, c, other, x, y, z, unrelated }) p.Year = 2010;
      a.Code = x.Code = "123456";
      var duplicate = dst.createParticipant(cat: dst.findCat('M'));
      duplicate.Name = z.Name; duplicate.Firstname = z.Firstname; duplicate.Year = z.Year;
      unrelated.Name = "Different"; // same local participant ID as other, but not same person.
      for (int slot = 1; slot <= 3; slot++)
      {
        int targetSlot = slot == 1 ? 1 : 5 - slot;
        var g = new TeamGroup(null, "U14", 1);
        src.Model.GetTeamGroups(slot).Add(g);
        var t = new Team(null, null, "SC Test", 1) { Group = g };
        src.Model.GetTeams(slot).Add(t);
        foreach (var p in new[] { a, b, c, other }) src.Model.SetTeamAssignment(p, slot, t);
        var manual = new Team(null, null, "Manual", 1);
        dst.Model.GetTeams(targetSlot).Add(manual);
        dst.Model.SetTeamAssignment(y, targetSlot, manual);

        var first = TeamRegistryImport.Apply(src.Model, slot, dst.Model, targetSlot);
        Assert.AreEqual(1, first.CreatedGroups);
        Assert.AreEqual(1, first.CreatedTeams);
        Assert.AreEqual(0, first.AssignedParticipants);
        Assert.IsNull(dst.Model.GetTeamAssignment(x, targetSlot));
        var imported = dst.Model.GetTeams(targetSlot).Single(team => team.Name == "SC Test");
        Assert.AreEqual("U14", imported.Group.Name);
        var second = TeamRegistryImport.Apply(src.Model, slot, dst.Model, targetSlot, true);
        Assert.AreEqual(0, second.CreatedGroups);
        Assert.AreEqual(0, second.CreatedTeams);
        Assert.AreEqual(1, second.ReusedTeams);
        Assert.AreEqual(1, second.AssignedParticipants);
        Assert.AreEqual(1, second.KeptAssignments);
        Assert.AreEqual(2, second.UnmatchedParticipants);
        Assert.AreSame(imported, dst.Model.GetTeamAssignment(x, targetSlot));
        Assert.AreSame(manual, dst.Model.GetTeamAssignment(y, targetSlot));
        Assert.IsNull(dst.Model.GetTeamAssignment(z, targetSlot));
        Assert.IsNull(dst.Model.GetTeamAssignment(unrelated, targetSlot));
        Assert.AreSame(t, src.Model.GetTeamAssignment(a, slot));
        Assert.AreEqual(5, dst.Model.GetParticipants().Count);
        Assert.AreEqual(0, TeamRegistryImport.Apply(src.Model, slot, dst.Model, targetSlot, true).AssignedParticipants);
      }
    }

    [TestMethod]
    [DeploymentItem(@"TestDataBases\TestDB_Empty.mdb")]
    public void TeamRegistryImport_MdbReopenAllSlots()
    {
      string sourcePath = TestUtilities.CreateWorkingFileFrom(testContextInstance.TestDeploymentDir, @"TestDB_Empty.mdb");
      string targetPath = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(sourcePath), Guid.NewGuid().ToString("N") + ".mdb");
      System.IO.File.Copy(sourcePath, targetPath);
      var sourceDb = new Database(); sourceDb.Connect(sourcePath);
      var targetDb = new Database(); targetDb.Connect(targetPath);
      var src = new AppDataModel(sourceDb);
      var dst = new AppDataModel(targetDb);
      try
      {
        var a = new Participant { Name = "Imported", Firstname = "Runner", Year = 2010, Code = "1234567" };
        var b = new Participant { Name = a.Name, Firstname = a.Firstname, Year = a.Year, Code = a.Code };
        src.GetParticipants().Add(a); dst.GetParticipants().Add(b);
        for (int slot = 1; slot <= 3; slot++)
        {
          var g = new TeamGroup(null, "Import group " + slot, 1);
          src.GetTeamGroups(slot).Add(g);
          var t = new Team(null, null, "Import team " + slot, 1) { Group = g };
          src.GetTeams(slot).Add(t);
          src.SetTeamAssignment(a, slot, t);
          Assert.AreEqual(1, TeamRegistryImport.Apply(src, slot, dst, slot, true).AssignedParticipants);
        }
        Assert.IsFalse(dst.GetTeams().Any(t => t.Name == "Import team 2" || t.Name == "Import team 3"));
        Assert.IsFalse(dst.GetTeamGroups().Any(g => g.Name == "Import group 2" || g.Name == "Import group 3"));
      }
      finally { src.Close(); dst.Close(); }
      targetDb = new Database(); targetDb.Connect(targetPath); dst = new AppDataModel(targetDb);
      try
      {
        var b = dst.GetParticipants().Single(p => p.Name == "Imported");
        for (int slot = 1; slot <= 3; slot++)
        {
          var team = dst.GetTeamAssignment(b, slot);
          Assert.IsNotNull(team);
          Assert.AreEqual("Import team " + slot, team.Name);
          Assert.AreEqual("Import group " + slot, team.Group.Name);
        }
      }
      finally { dst.Close(); }
    }

  }
}
