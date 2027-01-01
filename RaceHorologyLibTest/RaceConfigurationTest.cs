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
using System.Text;

namespace RaceHorologyLibTest
{
  /// <summary>
  /// Summary description for RaceConfigurationTest
  /// </summary>
  [TestClass]
  public class RaceConfigurationTest
  {
    public RaceConfigurationTest()
    {
      System.Threading.SynchronizationContext.SetSynchronizationContext(new System.Threading.SynchronizationContext());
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
    public void RaceConfigurationMerger_MainConfig()
    {
      RaceConfiguration baseConfig = new RaceConfiguration
      {
        Name = "BaseName",
        Runs = 2,
        DefaultGrouping = "DefaultG",
        ActiveFields = new List<string> { "eins", "zwei" },
        RaceResultView = "RaceResultView",
        RaceResultViewParams = new Dictionary<string, object>(),

        Run1_StartistView = "Run1_StartistView",
        Run1_StartistViewGrouping = "Run1_StartistViewGrouping",
        Run1_StartistViewParams = new Dictionary<string, object>(),

        Run2_StartistView = "Run2_StartistView",
        Run2_StartistViewGrouping = "Run2_StartistViewGrouping",
        Run2_StartistViewParams = new Dictionary<string, object>(),

        LivetimingParams = new Dictionary<string, string> { { "key", "value" } },

        ValueF = 100,
        ValueA = 200,
        MinimumPenalty = 300
      };

      RaceConfiguration newConfig = new RaceConfiguration
      {
        Name = "NewName",
        Runs = 3,
        DefaultGrouping = "DefaultH",
        ActiveFields = new List<string> { "drei", "view" },
        RaceResultView = "RaceResultView2",
        RaceResultViewParams = new Dictionary<string, object>(),

        Run1_StartistView = "Run1_StartistView2",
        Run1_StartistViewGrouping = "Run1_StartistViewGrouping2",
        Run1_StartistViewParams = new Dictionary<string, object>(),

        Run2_StartistView = "Run2_StartistView2",
        Run2_StartistViewGrouping = "Run2_StartistViewGrouping2",
        Run2_StartistViewParams = new Dictionary<string, object>(),

        LivetimingParams = new Dictionary<string, string> { { "key2", "value2" } },

        ValueF = 200,
        ValueA = 300,
        MinimumPenalty = 400
      };


      RaceConfiguration mergedConfig = RaceConfigurationMerger.MainConfig(baseConfig, newConfig, null);

      Assert.AreEqual("NewName", mergedConfig.Name);

      Assert.AreEqual("DefaultH", mergedConfig.DefaultGrouping);
      Assert.AreEqual("drei", mergedConfig.ActiveFields[0]);
      Assert.AreEqual("view", mergedConfig.ActiveFields[1]);
      Assert.AreEqual("RaceResultView2", mergedConfig.RaceResultView);
      Assert.AreEqual(0, mergedConfig.RaceResultViewParams.Count);

      Assert.AreEqual("Run1_StartistView2", mergedConfig.Run1_StartistView);
      Assert.AreEqual("Run1_StartistViewGrouping2", mergedConfig.Run1_StartistViewGrouping);
      Assert.AreEqual(0, mergedConfig.Run1_StartistViewParams.Count);
      Assert.AreEqual("Run2_StartistView2", mergedConfig.Run2_StartistView);
      Assert.AreEqual("Run2_StartistViewGrouping2", mergedConfig.Run2_StartistViewGrouping);
      Assert.AreEqual(0, mergedConfig.Run2_StartistViewParams.Count);

      // After this line, there must be the old values
      Assert.AreEqual(1, mergedConfig.LivetimingParams.Count);
      Assert.AreEqual("value", mergedConfig.LivetimingParams["key"]);
      Assert.AreEqual(100, mergedConfig.ValueF);
      Assert.AreEqual(200, mergedConfig.ValueA);
      Assert.AreEqual(300, mergedConfig.MinimumPenalty);
    }


    [TestMethod]
    public void RaceConfigurationCompare_MainConfig()
    {
      RaceConfiguration config1 = new RaceConfiguration
      {
        Name = "BaseName",
        Runs = 2,
        DefaultGrouping = "DefaultG",
        ActiveFields = new List<string> { "eins", "zwei" },
        RaceResultView = "RaceResultView",
        RaceResultViewParams = new Dictionary<string, object>(),

        Run1_StartistView = "Run1_StartistView",
        Run1_StartistViewGrouping = "Run1_StartistViewGrouping",
        Run1_StartistViewParams = new Dictionary<string, object>(),

        Run2_StartistView = "Run2_StartistView",
        Run2_StartistViewGrouping = "Run2_StartistViewGrouping",
        Run2_StartistViewParams = new Dictionary<string, object>(),

        LivetimingParams = new Dictionary<string, string> { { "key", "value" } },

        ValueF = 100,
        ValueA = 200,
        MinimumPenalty = 300
      };

      RaceConfiguration config2 = new RaceConfiguration(config1);

      Assert.IsTrue(RaceConfigurationCompare.MainConfig(config1, config2));
      config1.Runs = 3;
      Assert.IsFalse(RaceConfigurationCompare.MainConfig(config1, config2));
      config1.Runs = 2;
      Assert.IsTrue(RaceConfigurationCompare.MainConfig(config1, config2));
      config2.DefaultGrouping = "DefaultC";
      Assert.IsFalse(RaceConfigurationCompare.MainConfig(config1, config2));
      config2.DefaultGrouping = "DefaultG";
      Assert.IsTrue(RaceConfigurationCompare.MainConfig(config1, config2));

      config2.ActiveFields = new List<string> { "eins" };
      Assert.IsFalse(RaceConfigurationCompare.MainConfig(config1, config2));
      config2.ActiveFields = new List<string> { "eins", "zwei" };
      Assert.IsTrue(RaceConfigurationCompare.MainConfig(config1, config2));
      config1.ActiveFields = new List<string> { "eins" };
      Assert.IsFalse(RaceConfigurationCompare.MainConfig(config1, config2));
      config1.ActiveFields = new List<string> { "eins", "zwei" };
      Assert.IsTrue(RaceConfigurationCompare.MainConfig(config1, config2));

      config1.RaceResultView = "RaceResultView1";
      Assert.IsFalse(RaceConfigurationCompare.MainConfig(config1, config2));
      config1.RaceResultView = "RaceResultView";
      Assert.IsTrue(RaceConfigurationCompare.MainConfig(config1, config2));
    }

    [TestMethod]
    [DeploymentItem(@"raceconfigpresets\DSV Erwachsene.preset")]
    [DeploymentItem(@"raceconfigpresets\FIS Rennen Men.preset")]
    public void RaceConfigurationPresets_Test()
    {
      RaceConfigurationPresets cfgPresets = new RaceConfigurationPresets(".");

      var configs = cfgPresets.GetConfigurations();

      Assert.AreEqual(2, configs.Count);
      Assert.IsTrue(configs.ContainsKey("DSV Erwachsene"));
      Assert.IsTrue(configs.ContainsKey("FIS Rennen Men"));

      // Create new Config
      var newConfig = new RaceConfiguration(configs["FIS Rennen Men"]);
      newConfig.Runs = 3;
      cfgPresets.SaveConfiguration("FIS Rennen - neu", newConfig);
      Assert.AreEqual(3, configs.Count);
      Assert.IsTrue(configs.ContainsKey("DSV Erwachsene"));
      Assert.IsTrue(configs.ContainsKey("FIS Rennen Men"));
      Assert.IsTrue(configs.ContainsKey("FIS Rennen - neu"));

      // Delete a config
      cfgPresets.DeleteConfiguration("FIS Rennen Men");
      Assert.AreEqual(2, configs.Count);
      Assert.IsTrue(configs.ContainsKey("DSV Erwachsene"));
      Assert.IsTrue(configs.ContainsKey("FIS Rennen - neu"));
      Assert.AreEqual(3, cfgPresets.GetConfigurations()["FIS Rennen - neu"].Runs);

      // Create new Config with unsafe name
      var newConfig2 = new RaceConfiguration(configs["DSV Erwachsene"]);
      newConfig.Runs = 3;
      cfgPresets.SaveConfiguration(@"abc\*:;? 123", newConfig);
      Assert.AreEqual(3, configs.Count);
      Assert.IsTrue(configs.ContainsKey("DSV Erwachsene"));
      Assert.IsTrue(configs.ContainsKey(@"abc; 123"));
      Assert.IsTrue(configs.ContainsKey("FIS Rennen - neu"));

    }


    [TestMethod]
    [DeploymentItem(@"TestDataBases\TestDB_Empty.mdb")]
    [DeploymentItem(@"raceconfigpresets\Vereinsrennen - BestOfTwo.preset", @"raceconfigpresets")]
    public void GlobalRaceConfig_SaveAndLoad()
    {
      string dbFilename = TestUtilities.CreateWorkingFileFrom(testContextInstance.TestDeploymentDir, @"TestDB_Empty.mdb");

      RaceHorologyLib.Database db = new RaceHorologyLib.Database();
      db.Connect(dbFilename);
      AppDataModel model = new AppDataModel(db);

      // Default Config
      Assert.AreEqual("Vereinsrennen - BestOfTwo", model.GlobalRaceConfig.Name);

      var testConfig1 = new RaceConfiguration
      {
        Name = "BaseName",
        Runs = 2,
        DefaultGrouping = "DefaultG",
        ActiveFields = new List<string> { "eins", "zwei" },
        RaceResultView = "RaceResultView",
        RaceResultViewParams = new Dictionary<string, object>(),

        Run1_StartistView = "Run1_StartistView",
        Run1_StartistViewGrouping = "Run1_StartistViewGrouping",
        Run1_StartistViewParams = new Dictionary<string, object>(),

        Run2_StartistView = "Run2_StartistView",
        Run2_StartistViewGrouping = "Run2_StartistViewGrouping",
        Run2_StartistViewParams = new Dictionary<string, object>(),

        LivetimingParams = new Dictionary<string, string> { { "key", "value" } },

        ValueF = 100,
        ValueA = 200,
        MinimumPenalty = 300
      };

      // Check for PropertyChanged event
      string propertyChanged = null;
      model.PropertyChanged += delegate (object sender, System.ComponentModel.PropertyChangedEventArgs e)
      {
        propertyChanged = e.PropertyName;
      };

      model.GlobalRaceConfig = testConfig1;
      Assert.AreEqual("GlobalRaceConfig", propertyChanged);

      TestUtilities.AreEqualByJson(testConfig1, model.GlobalRaceConfig);
      model.Close();

      // Check saving and loading from in DB
      RaceHorologyLib.Database db2 = new RaceHorologyLib.Database();
      db2.Connect(dbFilename);
      AppDataModel model2 = new AppDataModel(db2);
      TestUtilities.AreEqualByJson(testConfig1, model2.GlobalRaceConfig);
    }


    [TestMethod]
    [DeploymentItem(@"TestDataBases\TestDB_Empty.mdb")]
    public void GlobalRaceConfig_InheritToRace()
    {
      TestDataGenerator tg = new TestDataGenerator();
      var model = tg.Model;

      var testConfig1 = new RaceConfiguration
      {
        Name = "BaseName",
        Runs = 2,
        DefaultGrouping = "DefaultG",
        ActiveFields = new List<string> { "eins", "zwei" },
        RaceResultView = "RaceResultView",
        RaceResultViewParams = new Dictionary<string, object>(),

        Run1_StartistView = "Run1_StartistView",
        Run1_StartistViewGrouping = "Run1_StartistViewGrouping",
        Run1_StartistViewParams = new Dictionary<string, object>(),

        Run2_StartistView = "Run2_StartistView",
        Run2_StartistViewGrouping = "Run2_StartistViewGrouping",
        Run2_StartistViewParams = new Dictionary<string, object>(),

        LivetimingParams = new Dictionary<string, string> { { "key", "value" } },

        ValueF = 100,
        ValueA = 200,
        MinimumPenalty = 300
      };

      model.GlobalRaceConfig = testConfig1;

      TestUtilities.AreEqualByJson(testConfig1, model.GlobalRaceConfig);
      TestUtilities.AreEqualByJson(testConfig1, model.GetRace(0).RaceConfiguration);

    }


    [TestMethod]
    [DeploymentItem(@"TestDataBases\TestDB_Empty.mdb")]
    [DeploymentItem(@"raceconfigpresets\Vereinsrennen - BestOfTwo.preset", @"raceconfigpresets")]
    public void GlobalRaceConfig_StaysGlobalAfterClearingLocalConfig_WithLegacyConfigFile()
    {
      string dbFilename = TestUtilities.CreateWorkingFileFrom(testContextInstance.TestDeploymentDir, @"TestDB_Empty.mdb");

      RaceHorologyLib.Database db = new RaceHorologyLib.Database();
      db.Connect(dbFilename);
      AppDataModel model = new AppDataModel(db);
      Race race = model.GetRace(0);

      // Legacy race config file (older versions stored the race config next to the database)
      string legacyConfigFile = System.IO.Path.Combine(
        System.IO.Path.GetDirectoryName(dbFilename),
        System.IO.Path.GetFileNameWithoutExtension(dbFilename) + "_" + race.RaceType.ToString() + ".config");
      var legacyConfig = model.GlobalRaceConfig.Copy();
      legacyConfig.Name = "Legacy";
      System.IO.File.WriteAllText(legacyConfigFile, Newtonsoft.Json.JsonConvert.SerializeObject(legacyConfig));

      var localConfig = model.GlobalRaceConfig.Copy();
      localConfig.Name = "Local";
      race.RaceConfiguration = localConfig;
      Assert.IsTrue(race.IsRaceConfigurationLocal);

      // "Globale Konfiguration nutzen"
      race.RaceConfiguration = null;
      Assert.IsFalse(race.IsRaceConfigurationLocal);

      // Save global config
      var globalConfig = model.GlobalRaceConfig.Copy();
      globalConfig.Name = "GlobalChanged";
      model.GlobalRaceConfig = globalConfig;

      Assert.IsFalse(race.IsRaceConfigurationLocal);
      Assert.AreEqual("GlobalChanged", race.RaceConfiguration.Name);
      model.Close();

      // Reopen
      RaceHorologyLib.Database db2 = new RaceHorologyLib.Database();
      db2.Connect(dbFilename);
      AppDataModel model2 = new AppDataModel(db2);
      Race race2 = model2.GetRaces().First(r => r.RaceType == race.RaceType);
      Assert.IsFalse(race2.IsRaceConfigurationLocal);
      Assert.AreEqual("GlobalChanged", race2.RaceConfiguration.Name);
      model2.Close();
    }


    [TestMethod]
    [DeploymentItem(@"raceconfigpresets\DSV Erwachsene.preset", @"raceconfigpresets")]
    [DeploymentItem(@"raceconfigpresets\DSV Schüler U14-U16.preset", @"raceconfigpresets")]
    [DeploymentItem(@"raceconfigpresets\FIS Rennen Men.preset", @"raceconfigpresets")]
    [DeploymentItem(@"raceconfigpresets\FIS Rennen Women.preset", @"raceconfigpresets")]
    [DeploymentItem(@"raceconfigpresets\Inline (allgemein).preset", @"raceconfigpresets")]
    [DeploymentItem(@"raceconfigpresets\Inline (Punkte).preset", @"raceconfigpresets")]
    [DeploymentItem(@"raceconfigpresets\KSC Ebersberg -U12.preset", @"raceconfigpresets")]
    [DeploymentItem(@"raceconfigpresets\KSC Ebersberg U14-.preset", @"raceconfigpresets")]
    [DeploymentItem(@"raceconfigpresets\SVM Schüler U12.preset", @"raceconfigpresets")]
    [DeploymentItem(@"raceconfigpresets\SVM Schüler U8-U10.preset", @"raceconfigpresets")]
    [DeploymentItem(@"raceconfigpresets\Vereinsrennen - BestOfTwo.preset", @"raceconfigpresets")]
    [DeploymentItem(@"raceconfigpresets\Vereinsrennen - Summe.preset", @"raceconfigpresets")]
    [DeploymentItem(@"TestDataBases\TestDB_Empty.mdb")]
    public void GlobalRaceConfig_DSVAlpinImport()
    {
      string dbFilename = TestUtilities.CreateWorkingFileFrom(testContextInstance.TestDeploymentDir, @"TestDB_Empty.mdb");

      AppDataModel configDBAndGetModel(CompetitionProperties.ECompetitionType type)
      {
        RaceHorologyLib.Database db = new RaceHorologyLib.Database();
        db.Connect(dbFilename);

        var compProp = db.GetCompetitionProperties();
        compProp.Type = type;
        db.UpdateCompetitionProperties(compProp);

        return new AppDataModel(db);
      }

      AppDataModel model;

      model = configDBAndGetModel(CompetitionProperties.ECompetitionType.FIS_Women);
      Assert.AreEqual("FIS Rennen - Damen", model.GlobalRaceConfig.Name);
      model = configDBAndGetModel(CompetitionProperties.ECompetitionType.FIS_Men);
      Assert.AreEqual("FIS Rennen - Herren", model.GlobalRaceConfig.Name);
      model = configDBAndGetModel(CompetitionProperties.ECompetitionType.DSV_Points);
      Assert.AreEqual("DSV Erwachsene", model.GlobalRaceConfig.Name);
      model = configDBAndGetModel(CompetitionProperties.ECompetitionType.DSV_NoPoints);
      Assert.AreEqual("DSV Erwachsene", model.GlobalRaceConfig.Name);
      model = configDBAndGetModel(CompetitionProperties.ECompetitionType.DSV_SchoolPoints);
      Assert.AreEqual("DSV Schüler U14-U16", model.GlobalRaceConfig.Name);
      model = configDBAndGetModel(CompetitionProperties.ECompetitionType.DSV_SchoolNoPoints);
      Assert.AreEqual("DSV Schüler U14-U16", model.GlobalRaceConfig.Name);
      model = configDBAndGetModel(CompetitionProperties.ECompetitionType.VersatilityPoints);
      Assert.AreEqual(null, model.GlobalRaceConfig.Name);
      model = configDBAndGetModel(CompetitionProperties.ECompetitionType.VersatilityNoPoints);
      Assert.AreEqual(null, model.GlobalRaceConfig.Name);
      model = configDBAndGetModel(CompetitionProperties.ECompetitionType.ClubInternal_BestRun);
      Assert.AreEqual("Vereinsrennen - BestOfTwo", model.GlobalRaceConfig.Name);
      model = configDBAndGetModel(CompetitionProperties.ECompetitionType.ClubInternal_Sum);
      Assert.AreEqual("Vereinsrennen - Summe", model.GlobalRaceConfig.Name);
      model = configDBAndGetModel(CompetitionProperties.ECompetitionType.Parallel);
      Assert.AreEqual(null, model.GlobalRaceConfig.Name);
      model = configDBAndGetModel(CompetitionProperties.ECompetitionType.Sledding_NoPoints);
      Assert.AreEqual(null, model.GlobalRaceConfig.Name);
      model = configDBAndGetModel(CompetitionProperties.ECompetitionType.Sledding_Points);
      Assert.AreEqual(null, model.GlobalRaceConfig.Name);
    }


    [TestMethod]
    [DeploymentItem(@"raceconfigpresets\DSV Erwachsene.preset", @"raceconfigpresets")]
    [DeploymentItem(@"raceconfigpresets\DSV Schüler U14-U16.preset", @"raceconfigpresets")]
    [DeploymentItem(@"raceconfigpresets\DSV Skitty-Cup.preset", @"raceconfigpresets")]
    [DeploymentItem(@"raceconfigpresets\FIS Rennen Men.preset", @"raceconfigpresets")]
    [DeploymentItem(@"raceconfigpresets\FIS Rennen Women.preset", @"raceconfigpresets")]
    [DeploymentItem(@"raceconfigpresets\Inline (allgemein).preset", @"raceconfigpresets")]
    [DeploymentItem(@"raceconfigpresets\Inline (Punkte).preset", @"raceconfigpresets")]
    [DeploymentItem(@"raceconfigpresets\KSC Ebersberg -U12.preset", @"raceconfigpresets")]
    [DeploymentItem(@"raceconfigpresets\KSC Ebersberg U14-.preset", @"raceconfigpresets")]
    [DeploymentItem(@"raceconfigpresets\SVM Schüler U12.preset", @"raceconfigpresets")]
    [DeploymentItem(@"raceconfigpresets\SVM Schüler U8-U10.preset", @"raceconfigpresets")]
    [DeploymentItem(@"raceconfigpresets\Vereinsrennen - BestOfTwo.preset", @"raceconfigpresets")]
    [DeploymentItem(@"raceconfigpresets\Vereinsrennen - Summe.preset", @"raceconfigpresets")]
    [DeploymentItem(@"TestDataBases\TestDB_Empty.mdb")]
    public void GlobalRaceConfig_DSVAlpinExport()
    {
      RaceConfigurationPresets cfgPresets = new RaceConfigurationPresets("raceconfigpresets");

      string dbFilename = TestUtilities.CreateWorkingFileFrom(testContextInstance.TestDeploymentDir, @"TestDB_Empty.mdb");
      Database db = new Database();
      db.Connect(dbFilename);
      AppDataModel model = new AppDataModel(db);

      RaceConfiguration config;
      config = cfgPresets.GetConfiguration("DSV Erwachsene");
      Assert.AreEqual(CompetitionProperties.ECompetitionType.DSV_Points, config.InternalDSVAlpinCompetitionTypeWrite);
      model.GlobalRaceConfig = config;
      Assert.AreEqual(CompetitionProperties.ECompetitionType.DSV_Points, db.GetCompetitionProperties().Type);

      config = cfgPresets.GetConfiguration("DSV Schüler U14-U16");
      Assert.AreEqual(CompetitionProperties.ECompetitionType.DSV_SchoolPoints, config.InternalDSVAlpinCompetitionTypeWrite);
      model.GlobalRaceConfig = config;
      Assert.AreEqual(CompetitionProperties.ECompetitionType.DSV_SchoolPoints, db.GetCompetitionProperties().Type);

      config = cfgPresets.GetConfiguration("DSV Skitty-Cup");
      Assert.AreEqual(CompetitionProperties.ECompetitionType.Parallel, config.InternalDSVAlpinCompetitionTypeWrite);
      model.GlobalRaceConfig = config;
      Assert.AreEqual(CompetitionProperties.ECompetitionType.Parallel, db.GetCompetitionProperties().Type);
      Assert.IsFalse(db.GetCompetitionProperties().WithPoints);

      config = cfgPresets.GetConfiguration("FIS Rennen Men");
      Assert.AreEqual(CompetitionProperties.ECompetitionType.FIS_Men, config.InternalDSVAlpinCompetitionTypeWrite);
      model.GlobalRaceConfig = config;
      Assert.AreEqual(CompetitionProperties.ECompetitionType.FIS_Men, db.GetCompetitionProperties().Type);

      config = cfgPresets.GetConfiguration("FIS Rennen Women");
      Assert.AreEqual(CompetitionProperties.ECompetitionType.FIS_Women, config.InternalDSVAlpinCompetitionTypeWrite);
      model.GlobalRaceConfig = config;
      Assert.AreEqual(CompetitionProperties.ECompetitionType.FIS_Women, db.GetCompetitionProperties().Type);

      config = cfgPresets.GetConfiguration("Inline (allgemein)");
      Assert.AreEqual(CompetitionProperties.ECompetitionType.ClubInternal_Sum, config.InternalDSVAlpinCompetitionTypeWrite);
      model.GlobalRaceConfig = config;
      Assert.AreEqual(CompetitionProperties.ECompetitionType.ClubInternal_Sum, db.GetCompetitionProperties().Type);

      config = cfgPresets.GetConfiguration("Inline (Punkte)");
      Assert.AreEqual(CompetitionProperties.ECompetitionType.DSV_Points, config.InternalDSVAlpinCompetitionTypeWrite);
      model.GlobalRaceConfig = config;
      Assert.AreEqual(CompetitionProperties.ECompetitionType.DSV_Points, db.GetCompetitionProperties().Type);

      config = cfgPresets.GetConfiguration("KSC Ebersberg -U12");
      Assert.AreEqual(CompetitionProperties.ECompetitionType.ClubInternal_BestRun, config.InternalDSVAlpinCompetitionTypeWrite);
      model.GlobalRaceConfig = config;
      Assert.AreEqual(CompetitionProperties.ECompetitionType.ClubInternal_BestRun, db.GetCompetitionProperties().Type);

      config = cfgPresets.GetConfiguration("KSC Ebersberg U14-");
      Assert.AreEqual(CompetitionProperties.ECompetitionType.ClubInternal_Sum, config.InternalDSVAlpinCompetitionTypeWrite);
      model.GlobalRaceConfig = config;
      Assert.AreEqual(CompetitionProperties.ECompetitionType.ClubInternal_Sum, db.GetCompetitionProperties().Type);

      config = cfgPresets.GetConfiguration("SVM Schüler U12");
      Assert.AreEqual(CompetitionProperties.ECompetitionType.ClubInternal_Sum, config.InternalDSVAlpinCompetitionTypeWrite);
      model.GlobalRaceConfig = config;
      Assert.AreEqual(CompetitionProperties.ECompetitionType.ClubInternal_Sum, db.GetCompetitionProperties().Type);

      config = cfgPresets.GetConfiguration("SVM Schüler U8-U10");
      Assert.AreEqual(CompetitionProperties.ECompetitionType.ClubInternal_BestRun, config.InternalDSVAlpinCompetitionTypeWrite);
      model.GlobalRaceConfig = config;
      Assert.AreEqual(CompetitionProperties.ECompetitionType.ClubInternal_BestRun, db.GetCompetitionProperties().Type);

      config = cfgPresets.GetConfiguration("Vereinsrennen - BestOfTwo");
      Assert.AreEqual(CompetitionProperties.ECompetitionType.ClubInternal_BestRun, config.InternalDSVAlpinCompetitionTypeWrite);
      model.GlobalRaceConfig = config;
      Assert.AreEqual(CompetitionProperties.ECompetitionType.ClubInternal_BestRun, db.GetCompetitionProperties().Type);

      config = cfgPresets.GetConfiguration("Vereinsrennen - Summe");
      Assert.AreEqual(CompetitionProperties.ECompetitionType.ClubInternal_Sum, config.InternalDSVAlpinCompetitionTypeWrite);
      model.GlobalRaceConfig = config;
      Assert.AreEqual(CompetitionProperties.ECompetitionType.ClubInternal_Sum, db.GetCompetitionProperties().Type);


      config = cfgPresets.GetConfiguration("Vereinsrennen - Summe");
      Assert.AreEqual(CompetitionProperties.ECompetitionType.ClubInternal_Sum, config.InternalDSVAlpinCompetitionTypeWrite);

      config.ActiveFields = new List<string>();
      model.GlobalRaceConfig = config;
      Assert.IsFalse(db.GetCompetitionProperties().WithPoints);
      Assert.IsFalse(db.GetCompetitionProperties().FieldActiveClub);
      Assert.IsFalse(db.GetCompetitionProperties().FieldActiveCode);
      Assert.IsFalse(db.GetCompetitionProperties().FieldActiveYear);
      Assert.IsFalse(db.GetCompetitionProperties().FieldActiveNation);

      config.ActiveFields = new List<string> { "Points" };
      model.GlobalRaceConfig = config;
      Assert.IsTrue(db.GetCompetitionProperties().WithPoints);
      Assert.IsFalse(db.GetCompetitionProperties().FieldActiveClub);
      Assert.IsFalse(db.GetCompetitionProperties().FieldActiveCode);
      Assert.IsFalse(db.GetCompetitionProperties().FieldActiveYear);
      Assert.IsFalse(db.GetCompetitionProperties().FieldActiveNation);

      config.ActiveFields = new List<string> { "Club" };
      model.GlobalRaceConfig = config;
      Assert.IsFalse(db.GetCompetitionProperties().WithPoints);
      Assert.IsTrue(db.GetCompetitionProperties().FieldActiveClub);
      Assert.IsFalse(db.GetCompetitionProperties().FieldActiveCode);
      Assert.IsFalse(db.GetCompetitionProperties().FieldActiveYear);
      Assert.IsFalse(db.GetCompetitionProperties().FieldActiveNation);

      config.ActiveFields = new List<string> { "Code" };
      model.GlobalRaceConfig = config;
      Assert.IsFalse(db.GetCompetitionProperties().WithPoints);
      Assert.IsFalse(db.GetCompetitionProperties().FieldActiveClub);
      Assert.IsTrue(db.GetCompetitionProperties().FieldActiveCode);
      Assert.IsFalse(db.GetCompetitionProperties().FieldActiveYear);
      Assert.IsFalse(db.GetCompetitionProperties().FieldActiveNation);

      config.ActiveFields = new List<string> { "Year" };
      model.GlobalRaceConfig = config;
      Assert.IsFalse(db.GetCompetitionProperties().WithPoints);
      Assert.IsFalse(db.GetCompetitionProperties().FieldActiveClub);
      Assert.IsFalse(db.GetCompetitionProperties().FieldActiveCode);
      Assert.IsTrue(db.GetCompetitionProperties().FieldActiveYear);
      Assert.IsFalse(db.GetCompetitionProperties().FieldActiveNation);

      config.ActiveFields = new List<string> { "Nation" };
      model.GlobalRaceConfig = config;
      Assert.IsFalse(db.GetCompetitionProperties().WithPoints);
      Assert.IsFalse(db.GetCompetitionProperties().FieldActiveClub);
      Assert.IsFalse(db.GetCompetitionProperties().FieldActiveCode);
      Assert.IsFalse(db.GetCompetitionProperties().FieldActiveYear);
      Assert.IsTrue(db.GetCompetitionProperties().FieldActiveNation);

      config.ActiveFields = new List<string> { "Year", "Nation", "Code", "Points", "Club" };
      model.GlobalRaceConfig = config;
      Assert.IsTrue(db.GetCompetitionProperties().WithPoints);
      Assert.IsTrue(db.GetCompetitionProperties().FieldActiveClub);
      Assert.IsTrue(db.GetCompetitionProperties().FieldActiveCode);
      Assert.IsTrue(db.GetCompetitionProperties().FieldActiveYear);
      Assert.IsTrue(db.GetCompetitionProperties().FieldActiveNation);
    }


    /// <summary>
    /// DSV Skitty-Cup: start lists grouped by class and within a class by start number,
    /// each class (birth year and sex) is ranked by the sum of both runs,
    /// NiZ/DIS/NQ get the Sollzeit (worst time of their class + 2s)
    /// </summary>
    [TestMethod]
    [DeploymentItem(@"raceconfigpresets\DSV Skitty-Cup.preset", @"raceconfigpresets")]
    public void Preset_DSVSkittyCup()
    {
      var cfg = new RaceConfigurationPresets("raceconfigpresets").GetConfiguration("DSV Skitty-Cup");

      var tg = new TestDataGenerator();
      tg.createCatsClassesGroups();
      var race = tg.Model.GetRace(0);
      race.RaceConfiguration = cfg;
      new ViewConfigurator(race).ConfigureRace(race);
      Assert.AreEqual(2, race.GetMaxRun());

      // The class 2011 got the lower start numbers, but the class 2010 is sorted first
      var c2010 = tg.findClass("2M (2010)");
      var c2011 = tg.findClass("2M (2011)");
      var cM = tg.findCat('M');
      tg.createRaceParticipant(cla: c2011, cat: cM);
      tg.createRaceParticipant(cla: c2011, cat: cM);
      tg.createRaceParticipant(cla: c2010, cat: cM);
      tg.createRaceParticipant(cla: c2010, cat: cM);
      tg.createRaceParticipant(cla: c2010, cat: cM);

      var run1 = race.GetRun(0);
      var run2 = race.GetRun(1);
      run1.SetRunTime(race.GetParticipant(1), TimeSpan.FromSeconds(60));
      run1.SetResultCode(race.GetParticipant(2), RunResult.EResultCode.NiZ);
      run1.SetRunTime(race.GetParticipant(3), TimeSpan.FromSeconds(50));
      run1.SetResultCode(race.GetParticipant(4), RunResult.EResultCode.DIS);
      run1.SetRunTime(race.GetParticipant(5), TimeSpan.FromSeconds(55));
      run2.SetRunTime(race.GetParticipant(1), TimeSpan.FromSeconds(60));
      run2.SetRunTime(race.GetParticipant(2), TimeSpan.FromSeconds(59));
      run2.SetRunTime(race.GetParticipant(3), TimeSpan.FromSeconds(52));
      run2.SetRunTime(race.GetParticipant(4), TimeSpan.FromSeconds(51));
      run2.SetRunTime(race.GetParticipant(5), TimeSpan.FromSeconds(50));

      foreach (var run in new[] { run1, run2 })
        CollectionAssert.AreEqual(new uint[] { 3, 4, 5, 1, 2 },
          System.Linq.Enumerable.ToList(System.Linq.Enumerable.Select(run.GetStartListProvider().GetViewList(), x => x.StartNumber)));

      // 2010: Sollzeit run 1 = 55 + 2 = 57 (worst of all would give 62) => 3: 102, 5: 105, 4: 108
      // 2011: Sollzeit run 1 = 60 + 2 = 62 => 1: 120, 2: 121
      var results = race.GetResultViewProvider().GetView().ViewToList<RaceResultItem>();
      CollectionAssert.AreEqual(new uint[] { 3, 5, 4, 1, 2 },
        System.Linq.Enumerable.ToList(System.Linq.Enumerable.Select(results, x => x.Participant.StartNumber)));
      CollectionAssert.AreEqual(new uint[] { 1, 2, 3, 1, 2 },
        System.Linq.Enumerable.ToList(System.Linq.Enumerable.Select(results, x => x.Position)));
      CollectionAssert.AreEqual(new TimeSpan?[] { TimeSpan.FromSeconds(102), TimeSpan.FromSeconds(105), TimeSpan.FromSeconds(108), TimeSpan.FromSeconds(120), TimeSpan.FromSeconds(121) },
        System.Linq.Enumerable.ToList(System.Linq.Enumerable.Select(results, x => x.TotalTime)));
    }


    [TestMethod]
    public void StartlistViewConfig_NormalizeLegacyKeys()
    {
      StartlistViewConfig.Normalize("Startlist_1stRun_Points_15", null, out string key, out var p);
      Assert.AreEqual(StartlistViewConfig.Run1_Points, key);
      Assert.AreEqual(15, StartlistViewConfig.GetInt(p, StartlistViewConfig.ParamDrawFirstN, -1));

      StartlistViewConfig.Normalize("Startlist_2nd_PreviousRun_30_OnlyWithResults", null, out key, out p);
      Assert.AreEqual(StartlistViewConfig.Run2_PreviousRun, key);
      Assert.AreEqual(30, StartlistViewConfig.GetInt(p, StartlistViewConfig.ParamReverseBestN, -1));
      Assert.IsFalse(StartlistViewConfig.GetBool(p, StartlistViewConfig.ParamAllowNonResults, true));

      StartlistViewConfig.Normalize("Startlist_2nd_PreviousRun_all_AlsoWithoutResults", null, out key, out p);
      Assert.AreEqual(StartlistViewConfig.Run2_PreviousRun, key);
      Assert.AreEqual(int.MaxValue, StartlistViewConfig.GetInt(p, StartlistViewConfig.ParamReverseBestN, -1));
      Assert.IsTrue(StartlistViewConfig.GetBool(p, StartlistViewConfig.ParamAllowNonResults, false));

      // Dynamic keys written by Issue #475 (arbitrary N, cumulative mode)
      StartlistViewConfig.Normalize("Startlist_2nd_Cumulative_7_AlsoWithoutResults", null, out key, out p);
      Assert.AreEqual(StartlistViewConfig.Run2_Cumulative, key);
      Assert.AreEqual(7, StartlistViewConfig.GetInt(p, StartlistViewConfig.ParamReverseBestN, -1));
      Assert.IsTrue(StartlistViewConfig.GetBool(p, StartlistViewConfig.ParamAllowNonResults, false));

      // Non-legacy keys stay untouched, missing parameters get their defaults
      StartlistViewConfig.Normalize(StartlistViewConfig.Run2_StartnumberDescending, null, out key, out p);
      Assert.AreEqual(StartlistViewConfig.Run2_StartnumberDescending, key);
      Assert.AreEqual(1, p.Count);
      Assert.IsTrue(StartlistViewConfig.GetBool(p, StartlistViewConfig.ParamAllowNonResults, false));

      StartlistViewConfig.Normalize(StartlistViewConfig.Run1_StartnumberAscending, null, out key, out p);
      Assert.AreEqual(0, p.Count);
    }


    [TestMethod]
    public void StartlistViewConfig_CompareAndCreate()
    {
      var newParams = new Dictionary<string, object>
      {
        { StartlistViewConfig.ParamReverseBestN, 30 },
        { StartlistViewConfig.ParamAllowNonResults, false }
      };

      // Legacy key equals base key + params
      Assert.IsTrue(StartlistViewConfig.AreEqual("Startlist_2nd_PreviousRun_30_OnlyWithResults", null, StartlistViewConfig.Run2_PreviousRun, newParams));
      Assert.IsFalse(StartlistViewConfig.AreEqual("Startlist_2nd_PreviousRun_15_OnlyWithResults", null, StartlistViewConfig.Run2_PreviousRun, newParams));
      Assert.IsTrue(StartlistViewConfig.AreEqual(StartlistViewConfig.Run1_StartnumberAscending, null, StartlistViewConfig.Run1_StartnumberAscending, new Dictionary<string, object>()));

      // Configuration of older versions (no params) equals the default parameters set via UI
      Assert.IsTrue(StartlistViewConfig.AreEqual(StartlistViewConfig.Run2_StartnumberAscending, null,
        StartlistViewConfig.Run2_StartnumberAscending, new Dictionary<string, object> { { StartlistViewConfig.ParamAllowNonResults, true } }));
      Assert.IsFalse(StartlistViewConfig.AreEqual(StartlistViewConfig.Run2_StartnumberAscending, null,
        StartlistViewConfig.Run2_StartnumberAscending, new Dictionary<string, object> { { StartlistViewConfig.ParamAllowNonResults, false } }));

      // Params survive JSON round trip (ints become longs)
      var cfg = new RaceConfiguration { Run2_StartistView = StartlistViewConfig.Run2_PreviousRun, Run2_StartistViewParams = newParams };
      var cfgLoaded = new RaceConfiguration();
      Newtonsoft.Json.JsonConvert.PopulateObject(Newtonsoft.Json.JsonConvert.SerializeObject(cfg), cfgLoaded);
      Assert.IsTrue(StartlistViewConfig.AreEqual(cfg.Run2_StartistView, cfg.Run2_StartistViewParams, cfgLoaded.Run2_StartistView, cfgLoaded.Run2_StartistViewParams));

      var factory = new ViewFactory();
      Assert.IsInstanceOfType(factory.Create(StartlistViewConfig.Run2_PreviousRun, cfgLoaded.Run2_StartistViewParams), typeof(BasedOnResultsFirstRunStartListViewProvider));
      Assert.IsInstanceOfType(factory.Create("Startlist_2nd_PreviousRun_all_AlsoWithoutResults"), typeof(BasedOnResultsFirstRunStartListViewProvider));
      Assert.IsInstanceOfType(factory.Create("Startlist_1stRun_Points_30"), typeof(DSVFirstRunStartListViewProvider));
      Assert.AreEqual(BasedOnResultsFirstRunStartListViewProvider.EBasedOn.SumOfPreviousRuns,
        factory.Create<BasedOnResultsFirstRunStartListViewProvider>(StartlistViewConfig.Run2_Cumulative).BasedOn);
      Assert.AreEqual(BasedOnResultsFirstRunStartListViewProvider.EBasedOn.BestOfPreviousRuns,
        factory.Create<BasedOnResultsFirstRunStartListViewProvider>(StartlistViewConfig.Run2_BestRun).BasedOn);
      Assert.AreEqual(BasedOnResultsFirstRunStartListViewProvider.EBasedOn.PreviousRun,
        factory.Create<BasedOnResultsFirstRunStartListViewProvider>("Startlist_2nd_PreviousRun_30_OnlyWithResults").BasedOn);
      Assert.IsInstanceOfType(factory.Create(StartlistViewConfig.Run1_Points), typeof(DSVFirstRunStartListViewProvider));
      Assert.IsNull(factory.Create("Unknown"));
    }


    [TestMethod]
    public void RaceConfigurationValidator_Test()
    {
      List<string> validate(string resultView, int runs)
        => RaceConfigurationValidator.Validate(new RaceConfiguration { RaceResultView = resultView, Runs = runs });

      // "2x Best of 2" needs exactly 4 runs
      Assert.AreEqual(0, validate("RaceResult_2xBestOf2", 4).Count);
      Assert.AreEqual(1, validate("RaceResult_2xBestOf2", 2).Count);
      Assert.AreEqual(1, validate("RaceResult_2xBestOf2", 3).Count);
      Assert.AreEqual(1, validate("RaceResult_2xBestOf2", 5).Count);
      StringAssert.Contains(validate("RaceResult_2xBestOf2", 2)[0], "4 Durchgänge");

      // "Summe der besten 2 Durchgänge" needs at least 2 runs
      Assert.AreEqual(1, validate("RaceResult_SumBest2", 1).Count);
      Assert.AreEqual(0, validate("RaceResult_SumBest2", 2).Count);
      Assert.AreEqual(0, validate("RaceResult_SumBest2", 3).Count);

      // Other calculations: no hints
      Assert.AreEqual(0, validate("RaceResult_Sum", 1).Count);
      Assert.AreEqual(0, validate("RaceResult_BestOfTwo", 2).Count);
      Assert.AreEqual(0, RaceConfigurationValidator.Validate(null).Count);
    }
  }
}
