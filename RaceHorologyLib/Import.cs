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

using ExcelDataReader;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.IO;
using System.IO.Compression;
using System.Linq;
using WebSocketSharp;

namespace RaceHorologyLib
{
  public interface IImportReader
  {

    DataSet Data { get; }

    List<string> Columns { get; }
  }


  public static class ImportUtils
  {
    internal static List<string> extractFields(DataSet ds)
    {
      List<string> ret = new List<string>();
      foreach (DataColumn col in ds.Tables[0].Columns)
      {
        ret.Add(col.ColumnName);
      }
      return ret;
    }
  }




  public class ImportReader : IImportReader
  {
    DataSet _dataSet;

    static private string[] txtExtensions = { ".csv", ".tsv", ".txt" };

    public ImportReader(string path)
    {
      using (var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
      using (IExcelDataReader reader = txtExtensions.Contains(System.IO.Path.GetExtension(path).ToLower())
        ? ExcelReaderFactory.CreateCsvReader(stream)
        : ExcelReaderFactory.CreateReader(stream))
      {
        _dataSet = reader.AsDataSet(new ExcelDataSetConfiguration() { ConfigureDataTable = (tableReader) => new ExcelDataTableConfiguration() { UseHeaderRow = true } });
      }

      Columns = ImportUtils.extractFields(_dataSet);
    }

    public DataSet Data { get { return _dataSet; } }

    public List<string> Columns { get; protected set; }

  }



  public class ImportZipReader : IImportReader
  {
    DataSet _dataSet;

    static private string[] txtExtensions = { ".csv", ".tsv", ".txt" };

    public ImportZipReader(string path)
    {
      IExcelDataReader reader;

      Stream dataStream = getDataStream(path);
      MemoryStream stream = new MemoryStream();
      dataStream.CopyTo(stream);

      reader = ExcelReaderFactory.CreateCsvReader(stream);
      _dataSet = reader.AsDataSet(new ExcelDataSetConfiguration() { ConfigureDataTable = (tableReader) => new ExcelDataTableConfiguration() { UseHeaderRow = true } });

      Columns = ImportUtils.extractFields(_dataSet);
    }

    Stream getDataStream(string zipPath)
    {
      ZipArchive archive = new ZipArchive(new FileStream(zipPath, FileMode.Open, FileAccess.Read, FileShare.Read), ZipArchiveMode.Read);

      {
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
          if (entry.FullName.StartsWith("T_") && entry.FullName.EndsWith(".txt"))
          {
            return entry.Open();
          }
        }
      }

      return null;
    }

    public DataSet Data { get { return _dataSet; } }

    public List<string> Columns { get; protected set; }
  }





  public class Mapping
  {
    public class MappingEntry
    {
      public string Key { get; set; }
      public string Value { get; set; }
    }


    ObservableCollection<MappingEntry> _mapping;
    List<string> _availableFields;
    List<string> _requiredFields;

    protected Mapping()
    {
    }

    public Mapping(IEnumerable<string> requiredFields, IEnumerable<string> availableFields)
    {
      initMapping(requiredFields, availableFields);
    }


    public void Assign(string requiredField, string providedField)
    {
      var mapEntry = _mapping.FirstOrDefault(m => m.Key == requiredField);
      if (mapEntry != null)
      {
        mapEntry.Value = providedField;
      }
      else
        _mapping.Add(new MappingEntry { Key = requiredField, Value = providedField });
    }


    public string MappedField(string requiredField)
    {
      var mapEntry = _mapping.FirstOrDefault(m => m.Key == requiredField);
      return mapEntry?.Value;
    }

    /// <summary>
    /// The mapping from required field => configured field
    /// </summary>
    public ObservableCollection<MappingEntry> MappingList { get { return _mapping; } private set { _mapping = value; } }

    /// <summary>
    /// Returns the available fields (used by the UI to populate the ComboBox)
    /// </summary>
    public List<string> AvailableFields { get { return _availableFields; } }

    /// <summary>
    /// Initially populates the mapping
    /// </summary>
    protected void initMapping(IEnumerable<string> requiredFields, IEnumerable<string> availableFields)
    {
      _availableFields = new List<string>();
      _availableFields.Add("---");
      _availableFields.AddRange(availableFields);

      _requiredFields = requiredFields.ToList();

      _mapping = new ObservableCollection<MappingEntry>();

      foreach (var v in _requiredFields)
      {
        Assign(v, guessMappedField(v));
      }
    }

    /// <summary>
    /// Tries to guess which field form the _availableFields maps best to the required field
    /// </summary>
    virtual protected string guessMappedField(string reqField, double threshold = 0.7)
    {
      double maxV = 0;
      int selI = 0;
      for (int i = 0; i < _availableFields.Count; i++)
      {
        foreach (var s in synonyms(reqField))
        {
          double val = StringComparison.ComparisonMetrics.Similarity(s, _availableFields[i],
            StringComparison.Enums.StringComparisonOption.UseHammingDistance | StringComparison.Enums.StringComparisonOption.UseRatcliffObershelpSimilarity
            );
          if (val > maxV)
          {
            selI = i;
            maxV = val;
          }
        }
      }

      if (maxV > threshold)
        return _availableFields[selI];

      return null;
    }

    /// <summary>
    /// Returns potential synonyms for the given field
    /// </summary>
    virtual protected List<string> synonyms(string field)
    {
      return new List<string> { field };
    }
  }

  /// <summary>
  /// Pre-configured mapping for participant mapping (participant import)
  /// </summary>
  public class ParticipantMapping : Mapping
  {
    /// <summary>
    /// Map defining the required fields and potential available fields
    /// </summary>
    static Dictionary<string, List<string>> _requiredField = new Dictionary<string, List<string>>
    {
      { "Name", new List<string>{ "Name", "Nachname" } },
      { "Firstname", new List<string>{"Vorname"} },
      { "Sex", new List<string>{"Geschlecht", "Kategorie", "Sex", "m/w" } },
      { "Class", new List<string>{"Class", "Klasse"} },
      { "Year", new List<string>{"Geburtsjahr", "Jahr", "Jahrgang", "JG" } },
      { "Club", new List<string>{"Club", "Verein"} },
      { "Nation", new List<string>{"Nation", "Verband", "Verbandskürzel" } },
      { "Code", new List<string>{"DSV-Id", "Code"} },
      { "SvId", new List<string>{"SvId", "SkiverbandId", "id" } },
    };

    public ParticipantMapping(List<string> availableFields) : base(_requiredField.Keys, availableFields)
    {
    }

    protected override List<string> synonyms(string field)
    {
      return _requiredField[field];
    }

  }


  /// <summary>
  /// Pre-configured mapping for race mapping (race import)
  /// </summary>
  public class RaceMapping : Mapping
  {
    /// <summary>
    /// Map defining the required fields and potential available fields
    /// </summary>
    static Dictionary<string, List<string>> _requiredField = new Dictionary<string, List<string>>
    {
      { "Name", new List<string>{ "Name", "Nachname" } },
      { "Firstname", new List<string>{"Vorname", "Firstname"} },
      { "Sex", new List<string>{"Geschlecht", "Kategorie", "Sex", "m/w"} },
      { "Class", new List<string>{"Class", "Klasse"} },
      { "Year", new List<string>{"Geburtsjahr", "Jahr", "Jahrgang", "JG", "Year" } },
      { "Club", new List<string>{"Club", "Verein"} },
      { "Nation", new List<string>{"Nation", "Verband", "Verbandskürzel" } },
      { "Code", new List<string>{"Code" } },
      { "SvId", new List<string>{ "DSV-Id", "SvId", "SkiverbandId", "id" } },
      { "Points", new List<string>{"Points", "Punkte"} },
      { "StartNumber", new List<string>{"start number", "Startnummer", "SN", "Bib"} },
      { "Team", new List<string>{"Mannschaft 1", "Mannschaft1", "Team 1", "Team1", "Mannschaft", "Team"} },
      { "Team2", new List<string>{"Mannschaft 2", "Mannschaft2", "Team 2", "Team2", "Wertung 2"} },
      { "Team3", new List<string>{"Mannschaft 3", "Mannschaft3", "Team 3", "Team3", "Wertung 3"} },
    };

    public RaceMapping(List<string> availableFields) : base(_requiredField.Keys, availableFields)
    {
    }

    protected override string guessMappedField(string reqField, double threshold = 0.7)
    {
      // Do not fuzzy-match Team 1 to Team 2/3 (or the reverse).
      if (reqField == "Team" || reqField == "Team2" || reqField == "Team3")
        return synonyms(reqField).Select(s => AvailableFields.FirstOrDefault(f => string.Equals(f.Trim(), s, global::System.StringComparison.OrdinalIgnoreCase)))
          .FirstOrDefault(f => f != null);
      return base.guessMappedField(reqField, threshold);
    }

    protected override List<string> synonyms(string field)
    {
      return _requiredField[field];
    }

  }


  public class ImportResults
  {
    int _success = 0;
    int _skip = 0;
    int _error = 0;
    List<string> _errors;

    public int SuccessCount { get { return _success; } }
    public int SkipCount { get { return _skip; } }
    public int ErrorCount { get { return _error; } }
    public List<string> Errors { get { return _errors; } }

    public ImportResults()
    {
      _errors = new List<string>();
    }


    public void AddSuccess()
    {
      _success++;
    }
    public void AddSkip()
    {
      _skip++;
    }

    public void AddError()
    {
      _error++;
    }

    public void AddError(string message)
    {
      _error++;
      _errors.Add(message);
    }

  }

  public interface IImport
  {
    ImportResults DoImport(DataSet ds);
  }

  public class BaseImportUtils
  {
    protected Mapping _mapping;
    protected ClassAssignment _classAssignment;


    protected BaseImportUtils(Mapping mapping, ClassAssignment classAssignment)
    {
      _mapping = mapping;
      _classAssignment = classAssignment;
    }

    public bool IsColumnAssigned(string field)
    {
      var columnName = _mapping.MappedField(field);
      return !(columnName == null || columnName == "---" || columnName == "");
    }

    public object GetValueAsObject(DataRow row, string field)
    {
      var columnName = _mapping.MappedField(field);

      if (columnName != null)
        if (row.Table.Columns.Contains(columnName))
          if (!row.IsNull(columnName))
            return row[columnName];

      return null;
    }

    public string GetValueAsString(DataRow row, string field)
    {
      return Convert.ToString(GetValueAsObject(row, field));
    }

    public double GetValueAsDouble(DataRow row, string field, double @default = 0.0)
    {
      object v = GetValueAsObject(row, field);
      if (v == null)
        return @default;

      try
      {
        return Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture);
      }
      catch (Exception)
      {
        return @default;
      }
    }

    public uint GetValueAsUint(DataRow row, string field, uint @default = 0)
    {
      object v = GetValueAsObject(row, field);
      if (v == null)
        return @default;

      try
      {
        return Convert.ToUInt32(v);
      }
      catch (Exception)
      {
        return @default;
      }
    }

    public void AssignClass(Participant participant)
    {
      if (_classAssignment != null)
        participant.Class = _classAssignment.DetermineClass(participant);
    }

  }




  public class ParticipantImportUtils : BaseImportUtils
  {
    protected IList<ParticipantCategory> _categories;
    protected IList<Team> _teams;

    public ParticipantImportUtils(Mapping mapping, IList<ParticipantCategory> categories, ClassAssignment classAssignment = null, IList<Team> teams = null)
      : base(mapping, classAssignment)
    {
      _categories = categories;
      _teams = teams;
    }

    public Participant CreateParticipant(DataRow row)
    {
      Participant p = new Participant();
      if (IsColumnAssigned("Name"))
        p.Name = getNameComaSeparated(GetValueAsString(row, "Name"));
      if (IsColumnAssigned("Firstname"))
        p.Firstname = getFirstNameComaSeparated(GetValueAsString(row, "Firstname"));
      if (IsColumnAssigned("Sex"))
        p.Sex = importSex(GetValueAsString(row, "Sex"));
      if (IsColumnAssigned("Club"))
        p.Club = GetValueAsString(row, "Club");
      if (IsColumnAssigned("Nation"))
        p.Nation = GetValueAsString(row, "Nation");
      if (IsColumnAssigned("SvId"))
        p.SvId = GetValueAsString(row, "SvId");
      if (IsColumnAssigned("Code"))
        p.Code = GetValueAsString(row, "Code");
      if (IsColumnAssigned("Year"))
        p.Year = GetValueAsUint(row, "Year");
      if (IsColumnAssigned("Class"))
        p.Class = importClass(GetValueAsString(row, "Class"));
      if (IsColumnAssigned("Team"))
        p.Team = importTeam(GetValueAsString(row, "Team"));
      return p;
    }

    string getNameComaSeparated(string name)
    {
      string res;
      var nameParts = name.Split(',');
      if (nameParts.Length > 1)
        res = nameParts[0];
      else
        res = name;

      return res.Trim();
    }

    string getFirstNameComaSeparated(string name)
    {
      string res;
      var nameParts = name.Split(',');
      if (nameParts.Length > 1)
        res = nameParts[nameParts.Length - 1];
      else
        res = name;

      return res.Trim();
    }

    public double GetPoints(DataRow row)
    {
      return GetValueAsDouble(row, "Points", -1);
    }


    public uint GetStartNumber(DataRow row)
    {
      return GetValueAsUint(row, "StartNumber", 0);
    }


    public bool SameParticpant(Participant p1, Participant p2)
    {
      if (!string.IsNullOrEmpty(p1.SvId) && !string.IsNullOrEmpty(p2.SvId))
        return p1.SvId == p2.SvId;

      if (!string.IsNullOrEmpty(p1.Code) && !string.IsNullOrEmpty(p2.Code))
        return p1.Code == p2.Code;

      return p1.Fullname == p2.Fullname
        && (!IsColumnAssigned("Year") || p1.Year == p2.Year)
        && (!IsColumnAssigned("Sex") || p1.Sex == p2.Sex);
    }


    public bool EqualsParticipant(Participant p1, DataRow row)
    {
      bool bRes = false;
      try
      {
        bRes = (!IsColumnAssigned("Name") || p1.Name == getNameComaSeparated(GetValueAsString(row, "Name")))
          && (!IsColumnAssigned("Firstname") || p1.Firstname == getFirstNameComaSeparated(GetValueAsString(row, "Firstname")))
          && (!IsColumnAssigned("Sex") || p1.Sex == importSex(GetValueAsString(row, "Sex")))
          && (!IsColumnAssigned("Club") || p1.Club == GetValueAsString(row, "Club"))
          && (!IsColumnAssigned("Nation") || p1.Nation == GetValueAsString(row, "Nation"))
          && (!IsColumnAssigned("SvId") || p1.SvId == GetValueAsString(row, "SvId"))
          && (!IsColumnAssigned("Code") || p1.Code == GetValueAsString(row, "Code"))
          && (!IsColumnAssigned("Year") || p1.Year == GetValueAsUint(row, "Year"));
      }
      catch (Exception)
      { }

      return bRes;
    }


    public Participant UpdateParticipant(Participant partExisting, Participant partImp)
    {
      if (IsColumnAssigned("Name"))
        partExisting.Name = partImp.Name;
      if (IsColumnAssigned("Firstname"))
        partExisting.Firstname = partImp.Firstname;
      if (IsColumnAssigned("Sex"))
        partExisting.Sex = partImp.Sex;
      if (IsColumnAssigned("Year"))
        partExisting.Year = partImp.Year;
      if (IsColumnAssigned("Club"))
        partExisting.Club = partImp.Club;
      if (IsColumnAssigned("SvId"))
        partExisting.SvId = partImp.SvId;
      if (IsColumnAssigned("Code"))
        partExisting.Code = partImp.Code;
      if (IsColumnAssigned("Nation"))
        partExisting.Nation = partImp.Nation;
      if (IsColumnAssigned("Class"))
        partExisting.Class = partImp.Class;
      if (IsColumnAssigned("Team"))
        partExisting.Team = partImp.Team;
      return partExisting;
    }


    ParticipantCategory importSex(string sex)
    {
      // Looks in category name first, afterwards in synonyms

      if (string.IsNullOrEmpty(sex))
        return null;

      char sexInvariant = char.ToLowerInvariant(sex[0]);

      ParticipantCategory category = null;
      foreach (var c in _categories)
      {
        if (char.ToLowerInvariant(c.Name) == sexInvariant)
        {
          category = c;
          break;
        }
      }

      if (category == null)
        foreach (var c in _categories)
        {
          if (!string.IsNullOrEmpty(c.Synonyms) && c.Synonyms.ToLowerInvariant().Contains(sexInvariant))
          {
            category = c;
            break;
          }
        }

      return category;
    }

    ParticipantClass importClass(string name)
    {
      ParticipantClass found = null;
      if (_classAssignment != null && !name.IsNullOrEmpty())
        found = _classAssignment.Classes.Find(c => c.Name.ToLowerInvariant().Contains(name.ToLowerInvariant()));
      return found;
    }

    public Dictionary<int, Team> ResolveAdditionalTeams(DataRow row, AppDataModel model)
    {
      var assignments = new Dictionary<int, Team>();
      for (int slot = 2; slot <= 3; slot++)
      {
        string field = "Team" + slot;
        if (!IsColumnAssigned(field)) continue;
        if (model == null) throw new InvalidOperationException("Mannschaft 2/3 benötigt einen Bewerb.");
        assignments[slot] = importTeam(GetValueAsString(row, field), model.GetTeams(slot));
      }
      return assignments;
    }

    Team importTeam(string name) => importTeam(name, _teams);

    Team importTeam(string name, IList<Team> teams)
    {
      if (teams == null || string.IsNullOrWhiteSpace(name))
        return null;

      name = name.Trim();
      var matches = teams.Where(t => string.Equals(t.Name?.Trim(), name, global::System.StringComparison.OrdinalIgnoreCase)).ToList();
      if (matches.Count > 1)
        throw new InvalidOperationException("Mehrdeutige Mannschaft: " + name);
      Team found = matches.SingleOrDefault();
      if (found == null)
      {
        found = new Team(null, null, name, 999);
        teams.Add(found);
      }
      return found;
    }


  }



  public class ParticipantImport : IImport
  {
    IList<Participant> _particpants;
    ParticipantImportUtils _partImportUtils;
    AppDataModel _dataModel;


    public ParticipantImport(IList<Participant> particpants, Mapping mapping, IList<ParticipantCategory> categories, ClassAssignment classAssignment = null, IList<Team> teams = null, AppDataModel dataModel = null)
    {
      _dataModel = dataModel;
      _particpants = particpants;
      _partImportUtils = new ParticipantImportUtils(mapping, categories, classAssignment, teams);
    }

    public bool OnlyUpdateExisting { get; set; } = false;


    public ImportResults DoImport(DataSet ds)
    {
      ImportResults impRes = new ImportResults();

      var rows = ds.Tables[0].Rows;

      foreach (DataRow row in rows)
      {
        try
        {
          var participant = ImportRow(row);
          if (participant != null) impRes.AddSuccess();
          else impRes.AddSkip();
        }
        catch (Exception)
        {
          impRes.AddError();
        }
      }

      return impRes;
    }


    public Participant ImportRow(DataRow row)
    {
      Participant partImported = null;

      Participant partCreated = _partImportUtils.CreateParticipant(row); // Only import assigned field

      Participant partExisting = findExistingParticpant(partCreated);
      if (partExisting == null && OnlyUpdateExisting) return null;
      var extraTeams = _partImportUtils.ResolveAdditionalTeams(row, _dataModel);
      if (partExisting != null)
        partImported = _partImportUtils.UpdateParticipant(partExisting, partCreated); // Only update assigned fields
      else if (!OnlyUpdateExisting)
        partImported = insertParticpant(partCreated);

      if (partImported != null)
      {
        if (partImported.Class == null)
          _partImportUtils.AssignClass(partImported);
        foreach (var assignment in extraTeams)
          _dataModel.SetTeamAssignment(partImported, assignment.Key, assignment.Value);
      }

      return partImported;
    }


    Participant findExistingParticpant(Participant partImp)
    {
      var pFound = _particpants.FirstOrDefault(p => _partImportUtils.SameParticpant(p, partImp));
      return pFound;
    }

    Participant insertParticpant(Participant partImp)
    {
      _particpants.Add(partImp);
      return partImp;
    }
  }


  public class RaceImport : IImport
  {
    Race _race;
    ParticipantImportUtils _partImportUtils;
    ParticipantImport _participantImport;

    public RaceImport(Race race, Mapping mapping, ClassAssignment classAssignment = null, IList<Team> teams = null)
    {
      _race = race;
      _partImportUtils = new ParticipantImportUtils(mapping, _race.GetDataModel().GetParticipantCategories(), classAssignment, teams);
      _participantImport = new ParticipantImport(_race.GetDataModel().GetParticipants(), mapping, _race.GetDataModel().GetParticipantCategories(), classAssignment, teams, _race.GetDataModel());
      _participantImport.OnlyUpdateExisting = this.OnlyUpdateExisting = false;
    }

    bool _onlyUpdateExisting;
    public bool OnlyUpdateExisting
    {
      get { return _onlyUpdateExisting; }
      set { if (_onlyUpdateExisting != value) { _onlyUpdateExisting = value; _participantImport.OnlyUpdateExisting = value; } }
    }


    public ImportResults DoImport(DataSet ds)
    {
      ImportResults impRes = new ImportResults();

      var rows = ds.Tables[0].Rows;
      foreach (DataRow row in rows)
      {
        try
        {
          RaceParticipant rp = ImportRow(row);
          if (rp != null) impRes.AddSuccess();
          else impRes.AddSkip();
        }
        catch (Exception)
        {
          impRes.AddError();
        }
      }

      return impRes;
    }


    public RaceParticipant ImportRow(DataRow row)
    {
      Participant importedParticipant = _participantImport.ImportRow(row);
      if (importedParticipant != null)
      {
        double points = _partImportUtils.GetPoints(row);
        uint sn = _partImportUtils.GetStartNumber(row);

        RaceParticipant rp = _race.AddParticipant(importedParticipant, sn, points);
        return rp;
      }
      return null;
    }
  }


  public class UpdatePointsImport : IImport
  {
    Race _race;
    ParticipantImportUtils _partImportUtils;

    Dictionary<string, DataRow> _id2row;


    public UpdatePointsImport(Race race, Mapping mapping)
    {
      _race = race;
      _partImportUtils = new ParticipantImportUtils(mapping, _race.GetDataModel().GetParticipantCategories(), null);

      _id2row = new Dictionary<string, DataRow>();
    }


    public ImportResults DoImport(DataSet ds)
    {
      buildDictionary(ds);

      ImportResults impRes = new ImportResults();

      // Update the points for all participants in the race
      foreach (var rp in _race.GetParticipants())
      {
        string key = string.Format("{0}_{1}", rp.Code, rp.SvId);

        try
        {
          DataRow row = _id2row[key];
          double points = _partImportUtils.GetPoints(row);
          rp.Points = points;
          impRes.AddSuccess();
        }
        catch (KeyNotFoundException)
        {
          rp.Points = 99999.99;
          impRes.AddError(string.Format("{0} (SvId: {1}) ist nicht der der Punktedatei. Punkte wurden auf {2:0.00} gesetzt", rp.Fullname, rp.SvId, rp.Points));
        }
        catch (Exception)
        {
          impRes.AddError();
        }
      }

      return impRes;
    }


    protected void buildDictionary(DataSet ds)
    {
      // Build map for fast and easy access to row
      var rows = ds.Tables[0].Rows;
      foreach (DataRow row in rows)
      {
        string key = string.Format("{0}_{1}", _partImportUtils.GetValueAsString(row, "Code"), _partImportUtils.GetValueAsString(row, "SvId"));
        _id2row.Add(key, row);
      }
    }


  }


}
