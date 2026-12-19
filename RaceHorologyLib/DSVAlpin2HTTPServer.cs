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
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using WebSocketSharp;
using WebSocketSharp.Net;
using WebSocketSharp.Server;

using RaceHorologyLib;
using System.Collections.Specialized;
using Newtonsoft.Json;
using System.ComponentModel;
using System.Windows;

namespace RaceHorologyLib
{
  /// <summary>
  /// Provides the web server backend for the mobile clients
  /// </summary>
  ///
  /// It starts a web server and user the provided DataModel in order to serve the data.
  ///
  /// Updates are propoageted immediately via WebSockets to the client.
  public class DSVAlpin2HTTPServer
  {
    private HttpServer _httpServer;
    private string _baseFolder;
    AppDataModel _dataModel;

    /// <summary>
    /// Returns the URL the Application WebPage is available
    /// </summary>
    /// <returns> The URL</returns>
    ///
    /// <remarks>
    /// Connect on a UDP socket has the following effect:
    /// it sets the destination for Send/Recv, discards all packets from other addresses,
    /// and - which is what we use - transfers the socket into "connected" state, settings
    /// its appropriate fields.This includes checking the existence of the route to the
    /// destination according to the system's routing table and setting the local endpoint accordingly.
    /// The last part seems to be undocumented officially but it looks like an integral trait
    /// of Berkeley sockets API (a side effect of UDP "connected" state) that works reliably
    /// in both Windows and Linux across versions and distributions.
    ///
    /// So, this method will give the local address that would be used to connect to the
    /// specified remote host. There is no real connection established, hence the specified
    /// remote ip can be unreachable.
    /// </remarks>
    public string GetUrl()
    {
      string localIP;
      try
      {
        using (System.Net.Sockets.Socket socket = new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.InterNetwork, System.Net.Sockets.SocketType.Dgram, 0))
        {
          socket.Connect("8.8.8.8", 65530);
          System.Net.IPEndPoint endPoint = socket.LocalEndPoint as System.Net.IPEndPoint;
          localIP = endPoint.Address.ToString();
        }
        return "http://" + localIP + ":" + _httpServer.Port + "/";
      }
      catch(System.Net.Sockets.SocketException)
      {
        return null;
      }
    }

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="port">The port number the web service shall be available</param>
    /// <param name="dm">The DataModel to use</param>
    public DSVAlpin2HTTPServer(UInt16 port)
    {
      // AppFolder + /webroot
      _baseFolder = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location), @"webroot");

      // Use the source folder in case the debugger is attached for easier development
      /*if (System.Diagnostics.Debugger.IsAttached)
      {
        // This will get the current WORKING directory (i.e. \bin\Debug)
        string workingDirectory = Environment.CurrentDirectory;         // or: Directory.GetCurrentDirectory() gives the same result

        // This will get the current PROJECT directory
        string projectDirectory = System.IO.Directory.GetParent(workingDirectory).Parent.Parent.FullName;
        _baseFolder = System.IO.Path.Combine(projectDirectory, @"webroot");
      }*/

      // Configure the server
      _httpServer = new HttpServer(port);
      _httpServer.Log.Level = LogLevel.Trace;
      _httpServer.DocumentRootPath = _baseFolder;

      // Set the HTTP GET request event.
      _httpServer.OnGet += OnGetHandler;
    }


    public delegate void DataModelChangedHandler(AppDataModel dm);
    public event DataModelChangedHandler DataModelChanged;
    public void UseDataModel(AppDataModel dm)
    {
      _dataModel = dm;

      var handler = DataModelChanged;
      handler?.Invoke(dm);
    }

    public AppDataModel DataModel { get { return _dataModel; } }


    /// <summary>
    /// Actually starts the server
    /// </summary>
    public bool Start()
    {
      try
      {
        _httpServer.AddWebSocketService<LiveDataBehavior>("/api/LiveData", (connection) => { connection.SetupThis(this); });

        _httpServer.Start();
        return true;
      }
      catch (Exception)
      {
      }
      return false;
    }

    /// <summary>
    /// Stops the server
    /// </summary>
    public void Stop()
    {
      _httpServer.Stop();
    }

    /// <summary>
    /// Get-Handler - Simple method to provide the web pages (e.g. html,javascript, ...)
    /// </summary>
    private void OnGetHandler(object sender, HttpRequestEventArgs e)
    {
      if (e.Request.RawUrl.StartsWith("/api/"))
      {
        HandleAPIRequest(e);
      }
      else
      {
        HandleStaticContentRequest(e);
      }
    }


    protected void HandleStaticContentRequest(HttpRequestEventArgs e)
    {
      var req = e.Request;
      var res = e.Response;

      // Ignore the query string, e.g. cache busters
      var path = req.RawUrl.Split('?')[0];
      // Directories (e.g. "/" or "/next/") resolve to their index.html
      if (path.EndsWith("/"))
        path += "index.html";

      byte[] contents;
      if (!e.TryReadFile(path, out contents))
      {
        res.StatusCode = (int)HttpStatusCode.NotFound;
        return;
      }

      if (_mimeTypes.TryGetValue(System.IO.Path.GetExtension(path), out var mimeType))
      {
        res.ContentType = mimeType.ContentType;
        if (mimeType.IsText)
          res.ContentEncoding = Encoding.UTF8;
      }

      res.WriteContent(contents);
    }

    static readonly Dictionary<string, (string ContentType, bool IsText)> _mimeTypes =
      new Dictionary<string, (string ContentType, bool IsText)>(StringComparer.OrdinalIgnoreCase)
      {
        { ".html",  ("text/html", true) },
        { ".js",    ("application/javascript", true) },
        { ".css",   ("text/css", true) },
        { ".svg",   ("image/svg+xml", true) },
        { ".json",  ("application/json", true) },
        { ".map",   ("application/json", true) },
        { ".png",   ("image/png", false) },
        { ".ico",   ("image/x-icon", false) },
        { ".woff2", ("font/woff2", false) },
      };

    protected void HandleAPIRequest(HttpRequestEventArgs e)
    {
      var res = e.Response;

      string output = LiveDataApi.GetResponse(_dataModel, e.Request.RawUrl);

      res.ContentType = "application/vnd.api+json";
      res.ContentEncoding = Encoding.UTF8;
      res.WriteContent(Encoding.UTF8.GetBytes(output));
    }
  }


  /// <summary>
  /// Answers the REST requests "/api/v0.1/..." of the web client.
  /// Used by the built-in web server and by the live relay client (requests forwarded by the external live server).
  /// </summary>
  public static class LiveDataApi
  {
    /// <param name="dataModel">The data model to use, may be null</param>
    /// <param name="rawUrl">Path and query, e.g. "/api/v0.1/races//runs/0/startlist?groupby=class"</param>
    /// <returns>The JSON document; an empty string if the requested race, run or list does not exist</returns>
    public static string GetResponse(AppDataModel dataModel, string rawUrl)
    {
      return GetResponse(dataModel, rawUrl, null);
    }

    /// <param name="selection">
    /// Race and race run for requests without them; a FixedRaceSelection also restricts all requests to its race.
    /// Null follows the current race and race run of the data model.
    /// </param>
    public static string GetResponse(AppDataModel dataModel, string rawUrl, LiveRaceSelection selection)
    {
      string apiVersion = null, listName = null;
      int raceNo = -1, runNo = -1;
      parseUrlPath(rawUrl, out apiVersion, out listName, out raceNo, out runNo);

      int queryStart = rawUrl.IndexOf('?');
      NameValueCollection queryString = System.Web.HttpUtility.ParseQueryString(queryStart >= 0 ? rawUrl.Substring(queryStart + 1) : string.Empty);

      // One link per race: other races are not accessible
      if (selection is FixedRaceSelection)
        raceNo = -1;

      Race race = null;
      if (raceNo < 0)
        race = selection != null ? selection.Race : dataModel?.GetCurrentRace();
      else
        race = dataModel?.GetRace(raceNo);

      // An empty run number (".../runs//...") selects the current run; without "runs" in the URL
      // (e.g. the race result list) no run is selected
      RaceRun raceRun = null;
      if (runNo == -1)
        raceRun = selection != null ? selection.RaceRun : dataModel?.GetCurrentRaceRun();
      else if (runNo >= 0)
        raceRun = race?.GetRun(runNo);

      string output = "";
      if (listName == "startlist")
      {
        if (raceRun != null)
          output = getStartList(raceRun, getGrouping(queryString));
      }
      else if (listName == "nextstarters")
      {
        if (raceRun != null)
          output = getRemainingStartersList(raceRun, getGrouping(queryString), getLimit(queryString));
      }
      else if (listName == "resultlist")
      {
        if (raceRun != null)
          output = getResultList(raceRun, getGrouping(queryString));
        else if (race != null)
          output = getResultList(race, getGrouping(queryString));
      }
      else if (listName == "metadata")
      {
        if (race != null)
        {
          var classes = dataModel.GetParticipantClasses().ToArray();
          var groups = dataModel.GetParticipantGroups().ToArray();
          var sex = new string[] { "M", "W" };
          var grouping = new string[] { "Class", "Group", "Sex" };
          var runs = race.GetMaxRun();

          output = JsonConversion.ConvertMetaData(classes, groups, sex, grouping, runs);
        }
      }

      return output;
    }


    static void parseUrlPath(string url, out string apiVersion, out string listName, out int raceNo, out int runNo)
    {
      var urlParts = url.Split('?');

      var urlPathParts = urlParts[0].Split('/');
      apiVersion = null;
      listName = null;
      raceNo = runNo = int.MinValue;

      int i = 0;
      while (i < urlPathParts.Length)
      {
        if (string.Equals(urlPathParts[i], "api", System.StringComparison.OrdinalIgnoreCase))
        {
          i++;
          apiVersion = urlPathParts[i];
        }
        else if (string.Equals(urlPathParts[i], "races", System.StringComparison.OrdinalIgnoreCase))
        {
          i++;
          try { raceNo = int.Parse(urlPathParts[i]); } catch (Exception) { raceNo = -1; }
        }
        else if (string.Equals(urlPathParts[i], "runs", System.StringComparison.OrdinalIgnoreCase))
        {
          i++;
          try { runNo = int.Parse(urlPathParts[i]); } catch (Exception) { runNo = -1; }
        }
        else
        {
          listName = urlPathParts[i];
        }

        i++;
      }
    }

    static string getGrouping(NameValueCollection queryString)
    {
      string grouping;
      string groupby = queryString.Get("groupby");

      switch (groupby)
      {
        case "class":
        case "Class":
          grouping = "Participant.Class";
          break;
        case "group":
        case "Group":
          grouping = "Participant.Group";
          break;
        case "sex":
        case "Sex":
          grouping = "Participant.Sex";
          break;
        default:
          grouping = null;
          break;
      }

      return grouping;
    }

    static string getSorting(NameValueCollection queryString)
    {
      string sorting;
      string sortby = queryString.Get("sortby");

      switch (sortby)
      {
        case "class":
          sorting = "Participant.Class";
          break;
        case "group":
          sorting = "Participant.Group";
          break;
        case "sex":
          sorting = "Participant.Sex";
          break;
        default:
          sorting = null;
          break;
      }

      return sorting;
    }


    static int getLimit(NameValueCollection queryString)
    {
      try
      {
        if (queryString.Get("limit")!=null)
          return int.Parse(queryString.Get("limit"));
      }
      catch(Exception)
      {}
      return -1;
    }


    static string getStartList(RaceRun raceRun, string grouping)
    {
      string output = "";

      Application.Current.Dispatcher.Invoke(() =>
      {
        ViewConfigurator viewConfigurator = new ViewConfigurator(raceRun.GetRace());
        using (StartListViewProvider vp = viewConfigurator.GetStartlistViewProvider(raceRun))
        {
          if (grouping != null)
            vp.ChangeGrouping(grouping);

          output = JsonConversion.ConvertStartList(vp.GetView());
        }
      });

      return output;
    }


    static string getRemainingStartersList(RaceRun raceRun, string grouping, int limit)
    {
      string output = "";

      Application.Current.Dispatcher.Invoke(() =>
      {
        ViewConfigurator viewConfigurator = new ViewConfigurator(raceRun.GetRace());
        using (var vp = viewConfigurator.GetRemainingStartersViewProvider(raceRun))
        {
          if (grouping != null)
            vp.ChangeGrouping(grouping);

          List<object> remaingStarters = new List<object>();
          int c = 0;
          foreach (var item in vp.GetView())
          {
            if (limit >= 0 && c >= limit)
              break;

            remaingStarters.Add(item);
            c++;
          }

          output = JsonConversion.ConvertOnStartList(remaingStarters);
        }
      });

      return output;
    }


    static string getResultList(RaceRun raceRun, string grouping)
    {
      string output = "";

      Application.Current.Dispatcher.Invoke(() =>
      {
        ViewConfigurator viewConfigurator = new ViewConfigurator(raceRun.GetRace());
        using (RaceRunResultViewProvider vp = viewConfigurator.GetRaceRunResultViewProvider(raceRun))
        {
          if (grouping != null)
            vp.ChangeGrouping(grouping);

          output = JsonConversion.ConvertRunResults(vp.GetView());
        }
      });

      return output;
    }


    static string getResultList(Race race, string grouping)
    {
        string output = "";

        Application.Current.Dispatcher.Invoke(() =>
        {
          ViewConfigurator viewConfigurator = new ViewConfigurator(race);
          using (RaceResultViewProvider vp = viewConfigurator.GetRaceResultViewProvider(race))
          {
            if (grouping != null)
              vp.ChangeGrouping(grouping);

            output = JsonConversion.ConvertRaceResults(vp.GetView(), (uint)race.GetMaxRun());
          }
        });

      return output;
    }
  }


  public abstract class DSVAlpinBaseBehavior : WebSocketBehavior
  {
    protected DSVAlpin2HTTPServer _server;

    ~DSVAlpinBaseBehavior()
    {
      TearDown();
    }

    public virtual void SetupThis(DSVAlpin2HTTPServer server)
    {
      _server = server;
      _server.DataModelChanged += OnDataModelChanged;

      // Populate initially
      OnDataModelChanged(_server.DataModel);
    }

    /// <remarks>Called multiple times (on close, on error and by the finalizer)</remarks>
    protected virtual void TearDown()
    {
      if (_server != null)
      {
        _server.DataModelChanged -= OnDataModelChanged;
        _server = null;
      }
    }

    protected abstract void OnDataModelChanged(AppDataModel dm);


    protected override void OnClose(CloseEventArgs e)
    {
      Log.Debug("Closing websocket:" + ToString() + ", " + e.Reason);
      TearDown();
    }

    protected override void OnError(ErrorEventArgs e)
    {
      Log.Error("Error on websocket:" + ToString() + ", " + e.ToString());
      TearDown();
    }
  }


  public abstract class LiveDataProvider : IDisposable
  {

    public class NewDataEventArgs : EventArgs
    {
      public string Data { get; set; }
    }

    public delegate void NewDataToSendHandler(object source, NewDataEventArgs eventData);
    public event NewDataToSendHandler NewDataToSend;
    protected void OnNewDataToSend(object source, NewDataEventArgs eventData)
    {
      NewDataToSendHandler handler = NewDataToSend;
      handler?.Invoke(source, eventData);
    }

    public abstract void SendInitial();

    public abstract void Dispose();
  }


  /// <summary>
  /// The race and race run the live data providers and LiveDataApi use if the request does not specify them
  /// </summary>
  public abstract class LiveRaceSelection : IDisposable
  {
    public abstract Race Race { get; }
    public abstract RaceRun RaceRun { get; }

    /// <summary>
    /// Race or race run changed
    /// </summary>
    public event EventHandler Changed;

    protected void OnChanged()
    {
      Changed?.Invoke(this, EventArgs.Empty);
    }

    public abstract void Dispose();
  }


  /// <summary>
  /// Follows the current race and race run of the data model (built-in web server)
  /// </summary>
  public class CurrentRaceSelection : LiveRaceSelection
  {
    readonly AppDataModel _dm;

    public CurrentRaceSelection(AppDataModel dm)
    {
      _dm = dm;
      _dm.CurrentRaceChanged += OnCurrentRaceChanged;
    }

    public override Race Race { get { return _dm.GetCurrentRace(); } }
    public override RaceRun RaceRun { get { return _dm.GetCurrentRaceRun(); } }

    void OnCurrentRaceChanged(object sender, AppDataModel.CurrentRaceEventArgs args)
    {
      OnChanged();
    }

    public override void Dispose()
    {
      _dm.CurrentRaceChanged -= OnCurrentRaceChanged;
    }
  }


  /// <summary>
  /// Always one race (external live server, one link per race). The race run is the current race run while the race
  /// is the current race, otherwise the race run that was current last (initially the first one).
  /// </summary>
  public class FixedRaceSelection : LiveRaceSelection
  {
    readonly AppDataModel _dm;
    readonly Race _race;
    RaceRun _raceRun;

    public FixedRaceSelection(AppDataModel dm, Race race)
    {
      _dm = dm;
      _race = race;
      _raceRun = race.GetRuns().FirstOrDefault();
      updateRaceRun();
      _dm.CurrentRaceChanged += OnCurrentRaceChanged;
    }

    public override Race Race { get { return _race; } }
    public override RaceRun RaceRun { get { return _raceRun; } }

    void OnCurrentRaceChanged(object sender, AppDataModel.CurrentRaceEventArgs args)
    {
      if (updateRaceRun())
        OnChanged();
    }

    bool updateRaceRun()
    {
      RaceRun current = _dm.GetCurrentRaceRun();
      if (current == null || current == _raceRun || current.GetRace() != _race)
        return false;

      _raceRun = current;
      return true;
    }

    public override void Dispose()
    {
      _dm.CurrentRaceChanged -= OnCurrentRaceChanged;
    }
  }


  /// <summary>
  /// The live data providers the web client expects; forwards their messages via NewDataToSend
  /// </summary>
  public class LiveDataProviderSet : IDisposable
  {
    List<LiveDataProvider> _liveProvider = new List<LiveDataProvider>();
    readonly LiveRaceSelection _selection;

    public event LiveDataProvider.NewDataToSendHandler NewDataToSend;

    /// <summary>
    /// Follows the current race and race run
    /// </summary>
    public LiveDataProviderSet(AppDataModel dm)
      : this(new CurrentRaceSelection(dm))
    { }

    /// <summary>
    /// Always the given race, see FixedRaceSelection
    /// </summary>
    public LiveDataProviderSet(AppDataModel dm, Race race)
      : this(new FixedRaceSelection(dm, race))
    { }

    /// <param name="selection">Disposed together with this set</param>
    LiveDataProviderSet(LiveRaceSelection selection)
    {
      _selection = selection;

      //Add(new StartListDataProvider(selection));
      Add(new RaceDataProvider(selection));
      Add(new RemainingStartListDataProvider(selection, 3));
      Add(new OnTrackDataProvider(selection));
      Add(new OnTrackEventsProvider(selection));
      //Add(new RaceRunDataProvider(selection));
      Add(new RaceResultDataProvider(selection));
    }

    public LiveRaceSelection Selection { get { return _selection; } }

    /// <summary>
    /// Sends the current state of all lists
    /// </summary>
    public void SendInitial()
    {
      foreach (var p in _liveProvider.ToArray())
        p.SendInitial();
    }

    public void Dispose()
    {
      while (_liveProvider.Count() > 0)
      {
        var provider = _liveProvider[_liveProvider.Count() - 1];
        provider.NewDataToSend -= OnSendNewData;
        _liveProvider.Remove(provider);
        provider.Dispose();
      }
      _selection.Dispose();
    }

    void Add(LiveDataProvider provider)
    {
      _liveProvider.Add(provider);
      provider.NewDataToSend += OnSendNewData;
    }

    void OnSendNewData(object source, LiveDataProvider.NewDataEventArgs eventData)
    {
      NewDataToSend?.Invoke(source, eventData);
    }
  }


  public class LiveDataBehavior : DSVAlpinBaseBehavior
  {
    LiveDataProviderSet _providers;

    protected override void TearDown()
    {
      DisposeProviders();

      // Otherwise closed connections keep on getting their providers re-created whenever a database is opened
      base.TearDown();
    }


    protected override void OnDataModelChanged(AppDataModel dm)
    {
      DisposeProviders();

      if (dm != null)
      {
        _providers = new LiveDataProviderSet(dm);
        _providers.NewDataToSend += OnSendNewData;

        // Clients connected before the database was opened already asked for the initial data
        if (State == WebSocketState.Open)
          _providers.SendInitial();
      }
    }


    void DisposeProviders()
    {
      if (_providers != null)
      {
        _providers.NewDataToSend -= OnSendNewData;
        _providers.Dispose();
        _providers = null;
      }
    }


    protected void OnSendNewData(object source, LiveDataProvider.NewDataEventArgs eventData)
    {
      try
      {
        Send(eventData.Data);
      }
      catch (Exception)
      { }
    }


    protected override void OnMessage(MessageEventArgs e)
    {
      _providers?.SendInitial();
    }
  }


  public class StartListDataProvider : LiveDataProvider
  {
    LiveRaceSelection _selection;
    ViewProviderListObserver _notifier;
    System.Timers.Timer _timer;

    public StartListDataProvider(LiveRaceSelection selection)
    {
      _selection = selection;
      Application.Current.Dispatcher.Invoke(() =>
      {
        _notifier = ViewProviderListObserver.ForStartList(_selection.Race.GetRun(0));
        _notifier.CollectionChanged += StartListChanged;
        _notifier.ItemChanged += StartListItemChanged;
      });
    }

    public override void Dispose()
    {
      _notifier.CollectionChanged -= StartListChanged;
      _notifier.ItemChanged -= StartListItemChanged;
      _notifier.Dispose();
      _notifier = null;
      _timer = null;
    }

    public override void SendInitial()
    {
      SendStartList();
    }

    private void StartListChanged(object sender, NotifyCollectionChangedEventArgs args)
    {
      SendStartList();
    }
    private void StartListItemChanged(object sender, PropertyChangedEventArgs args)
    {
      SendStartList();
    }

    void SendStartList()
    {
      if (_timer != null)
        _timer.Stop();
      else
      {
        _timer = new System.Timers.Timer(200);
        _timer.Elapsed += DoSendStartList;
        _timer.AutoReset = false;
        _timer.Enabled = true;
      }

      _timer.Start();
    }

    void DoSendStartList(object sender, System.Timers.ElapsedEventArgs e)
    {
      string output=null;
      Application.Current.Dispatcher.Invoke(() =>
      {
        output = JsonConversion.ConvertStartList(_selection.Race.GetRun(0).GetStartList());
      });

      OnNewDataToSend(this, new NewDataEventArgs { Data = output });
    }
  }



  public class RemainingStartListDataProvider : LiveDataProvider
  {
    int _limit;
    LiveRaceSelection _selection;
    RaceRun _currentRace;
    RemainingStartListViewProvider _rslVP;
    ItemsChangedNotifier _notifier;
    System.Timers.Timer _timer;


    public RemainingStartListDataProvider(LiveRaceSelection selection, int limit)
    {
      _limit = limit;
      _selection = selection;
      _selection.Changed += OnSelectionChanged;

      ListenToCurrentRaceRun();
    }

    private void OnSelectionChanged(object sender, EventArgs args)
    {
      ListenToCurrentRaceRun();
    }

    private void ListenToCurrentRaceRun()
    {
      if (_currentRace != _selection.RaceRun)
      {
        if (_currentRace != null)
          _currentRace.PropertyChanged -= OnRaceRunPropertyChanged;

        _currentRace = _selection.RaceRun;
        if (_currentRace != null)
          _currentRace.PropertyChanged += OnRaceRunPropertyChanged;

        ObserveRemainingStartList();

        SendStartList();
      }
    }

    // The start list provider gets replaced in case of a new race configuration
    private void OnRaceRunPropertyChanged(object sender, PropertyChangedEventArgs e)
    {
      if (e.PropertyName == RaceRun.StartListProviderProperty)
      {
        ObserveRemainingStartList();
        SendStartList();
      }
    }

    private void ObserveRemainingStartList()
    {
      if (_notifier != null)
      {
        _notifier.CollectionChanged -= StartListChanged;
        _notifier.ItemChanged -= StartListItemChanged;
        _notifier = null;
      }

      Application.Current.Dispatcher.Invoke(() =>
      {
        _rslVP?.Dispose();
        _rslVP = null;

        // No current race run, e.g. a database without any race
        if (_currentRace == null)
          return;

        _rslVP = new RemainingStartListViewProvider();
        _rslVP.Init(_currentRace.GetStartListProvider(), _currentRace);

        _notifier = new ItemsChangedNotifier(_rslVP.GetView());
        _notifier.CollectionChanged += StartListChanged;
        _notifier.ItemChanged += StartListItemChanged;
      });
    }

    public override void Dispose()
    {
      _selection.Changed -= OnSelectionChanged;
      if (_currentRace != null)
        _currentRace.PropertyChanged -= OnRaceRunPropertyChanged;

      if (_notifier != null)
      {
        _notifier.CollectionChanged -= StartListChanged;
        _notifier.ItemChanged -= StartListItemChanged;
      }
      Application.Current?.Dispatcher.Invoke(() => _rslVP?.Dispose());
      _rslVP = null;
      _notifier = null;
      _timer = null;
    }

    public override void SendInitial()
    {
      SendStartList();
    }

    private void StartListChanged(object sender, NotifyCollectionChangedEventArgs args)
    {
      SendStartList();
    }
    private void StartListItemChanged(object sender, PropertyChangedEventArgs args)
    {
      SendStartList();
    }

    void SendStartList()
    {
      if (_timer != null)
        _timer.Stop();
      else
      {
        _timer = new System.Timers.Timer(200);
        _timer.Elapsed += DoSendStartList;
        _timer.AutoReset = false;
        _timer.Enabled = true;
      }

      _timer.Start();
    }

    void DoSendStartList(object sender, System.Timers.ElapsedEventArgs e)
    {
      string output = null;
      Application.Current.Dispatcher.Invoke(() =>
      {
        List<object> remaingStarters = new List<object>();
        int c = 0;
        foreach (var item in (System.Collections.IEnumerable)_rslVP?.GetView() ?? new object[0])
        {
          if (_limit >= 0 && c >= _limit)
            break;

          remaingStarters.Add(item);
          c++;
        }

        output = JsonConversion.ConvertOnStartList(remaingStarters);
      });

      OnNewDataToSend(this, new NewDataEventArgs { Data = output });
    }
  }





  public class RaceRunDataProvider : LiveDataProvider
  {
    LiveRaceSelection _selection;
    RaceRun _currentRace;
    ViewProviderListObserver _notifier;
    System.Timers.Timer _timer;

    public RaceRunDataProvider(LiveRaceSelection selection)
    {
      _selection = selection;
      _selection.Changed += OnSelectionChanged;

      ListenToCurrentRaceRun();
    }

    public override void Dispose()
    {
      _selection.Changed -= OnSelectionChanged;

      _notifier.CollectionChanged -= ResultListChanged;
      _notifier.ItemChanged -= ResultListItemChanged;
      _notifier.Dispose();
      _notifier = null;
      _timer = null;
    }

    private void OnSelectionChanged(object sender, EventArgs args)
    {
      ListenToCurrentRaceRun();
    }

    private void ListenToCurrentRaceRun()
    {
      if (_currentRace != _selection.RaceRun)
      {

        if (_notifier != null)
        {
          _notifier.CollectionChanged -= ResultListChanged;
          _notifier.ItemChanged -= ResultListItemChanged;
          _notifier.Dispose();
          _notifier = null;
        }

        Application.Current.Dispatcher.Invoke(() =>
        {
          _notifier = ViewProviderListObserver.ForResults(_selection.RaceRun);
          _notifier.CollectionChanged += ResultListChanged;
          _notifier.ItemChanged += ResultListItemChanged;
        });

        _currentRace = _selection.RaceRun;

        SendResultList();
      }
    }

    public override void SendInitial()
    {
      SendResultList();
    }


    private void ResultListChanged(object sender, NotifyCollectionChangedEventArgs args)
    {
      SendResultList();
    }

    private void ResultListItemChanged(object sender, PropertyChangedEventArgs args)
    {
      SendResultList();
    }


    void SendResultList()
    {
      if (_timer != null)
        _timer.Stop();
      else
      {
        _timer = new System.Timers.Timer(200);
        _timer.Elapsed += DoSendResultList;
        _timer.AutoReset = false;
        _timer.Enabled = true;
      }

      _timer.Start();
    }

    void DoSendResultList(object sender, System.Timers.ElapsedEventArgs e)
    {
      string output = null;
      Application.Current.Dispatcher.Invoke(() =>
      {
        output = JsonConversion.ConvertRunResults(_selection.RaceRun.GetResultView());
      });

      OnNewDataToSend(this, new NewDataEventArgs { Data = output });
    }
  }


  public class OnTrackDataProvider : LiveDataProvider
  {
    LiveRaceSelection _selection;
    RaceRun _currentRace;
    ItemsChangedNotifier _notifier;

    public OnTrackDataProvider(LiveRaceSelection selection)
    {
      _selection = selection;
      _selection.Changed += OnSelectionChanged;

      ListenToCurrentRaceRun();
    }

    public override void Dispose()
    {
      _selection.Changed -= OnSelectionChanged;

      if (_notifier != null)
      {
        _notifier.CollectionChanged -= ResultListChanged;
        _notifier.ItemChanged -= ResultListItemChanged;
        _notifier = null;
      }
    }

    private void OnSelectionChanged(object sender, EventArgs args)
    {
      ListenToCurrentRaceRun();
    }

    private void ListenToCurrentRaceRun()
    {
      if (_currentRace != _selection.RaceRun)
      {

        if (_notifier != null)
        {
          _notifier.CollectionChanged -= ResultListChanged;
          _notifier.ItemChanged -= ResultListItemChanged;
          _notifier = null;
        }

        _currentRace = _selection.RaceRun;

        // No current race run, e.g. a database without any race
        if (_currentRace != null)
        {
          Application.Current.Dispatcher.Invoke(() =>
          {
            _notifier = new ItemsChangedNotifier(_currentRace.GetOnTrackList());
            _notifier.CollectionChanged += ResultListChanged;
            _notifier.ItemChanged += ResultListItemChanged;
          });
        }

        SendResultList();
      }
    }

    public override void SendInitial()
    {
      SendResultList();
    }


    private void ResultListChanged(object sender, NotifyCollectionChangedEventArgs args)
    {
      SendResultList();
    }

    private void ResultListItemChanged(object sender, PropertyChangedEventArgs args)
    {
      SendResultList();
    }


    void SendResultList()
    {
      string output = null;
      Application.Current.Dispatcher.Invoke(() =>
      {
        output = JsonConversion.ConvertOnTrack((System.Collections.IEnumerable)_selection.RaceRun?.GetOnTrackList() ?? new object[0]);
      });

      OnNewDataToSend(this, new NewDataEventArgs { Data = output });
    }
  }





  public class OnTrackEventsProvider : LiveDataProvider
  {
    LiveRaceSelection _selection;
    RaceRun _currentRace;

    public OnTrackEventsProvider(LiveRaceSelection selection)
    {
      _selection = selection;
      _selection.Changed += OnSelectionChanged;

      ListenToCurrentRaceRun();
    }

    public override void Dispose()
    {
      _selection.Changed -= OnSelectionChanged;
      if (_currentRace != null)
        _currentRace.OnTrackChanged -= OnSomethingChanged;
    }

    private void OnSelectionChanged(object sender, EventArgs args)
    {
      ListenToCurrentRaceRun();
    }

    private void ListenToCurrentRaceRun()
    {
      if (_currentRace != _selection.RaceRun)
      {

        if (_currentRace != null)
          _currentRace.OnTrackChanged -= OnSomethingChanged;

        _currentRace = _selection.RaceRun;

        if (_currentRace != null)
          _currentRace.OnTrackChanged += OnSomethingChanged;
      }
    }

    public override void SendInitial()
    {
    }


    private void OnSomethingChanged(object sender, RaceParticipant participantEnteredTrack, RaceParticipant participantLeftTrack, RunResult currentRunResult)
    {
      RaceParticipant particpant = null;

      string eventType = null;
      if (participantEnteredTrack != null)
      {
        eventType = "Started";
        particpant = participantEnteredTrack;
      }
      if (participantLeftTrack != null)
      {
        eventType = "Finished";
        particpant = participantLeftTrack;
      }

      string output = JsonConversion.ConvertEvent(particpant, eventType, currentRunResult);

      OnNewDataToSend(this, new NewDataEventArgs { Data = output });
    }

  }





  public class RaceResultDataProvider : LiveDataProvider
  {
    LiveRaceSelection _selection;
    Race _currentRace;
    ViewProviderListObserver _notifier;
    System.Timers.Timer _timer;

    public RaceResultDataProvider(LiveRaceSelection selection)
    {
      _selection = selection;
      _selection.Changed += OnSelectionChanged;

      ListenToCurrentRace();
    }

    public override void Dispose()
    {
      _selection.Changed -= OnSelectionChanged;
      stopObserving();
      _timer = null;
    }

    private void OnSelectionChanged(object sender, EventArgs args)
    {
      ListenToCurrentRace();
    }

    private void ListenToCurrentRace()
    {
      if (_currentRace != _selection.Race)
      {
        stopObserving();

        _currentRace = _selection.Race;

        // No current race, e.g. a database without any race
        if (_currentRace != null)
        {
          Application.Current.Dispatcher.Invoke(() =>
          {
            _notifier = ViewProviderListObserver.ForResults(_currentRace);
            _notifier.CollectionChanged += DataListChanged;
            _notifier.ItemChanged += DataListItemChanged;
          });

          SendResultList();
        }
      }
    }

    private void stopObserving()
    {
      if (_notifier != null)
      {
        _notifier.CollectionChanged -= DataListChanged;
        _notifier.ItemChanged -= DataListItemChanged;
        _notifier.Dispose();
        _notifier = null;
      }
    }

    public override void SendInitial()
    {
      SendResultList();
    }

    private void DataListChanged(object sender, NotifyCollectionChangedEventArgs args)
    {
      SendResultList();
    }
    private void DataListItemChanged(object sender, PropertyChangedEventArgs args)
    {
      SendResultList();
    }

    void SendResultList()
    {
      if (_timer != null)
        _timer.Stop();
      else
      {
        _timer = new System.Timers.Timer(200);
        _timer.Elapsed += DoSendResultList;
        _timer.AutoReset = false;
        _timer.Enabled = true;
      }

      _timer.Start();
    }

    void DoSendResultList(object sender, System.Timers.ElapsedEventArgs e)
    {
      string output = null;
      Application.Current.Dispatcher.Invoke(() =>
      {
        Race race = _selection.Race;
        if (race != null)
          output = JsonConversion.ConvertRaceResults(race.GetResultViewProvider().GetView(), (uint)race.GetMaxRun());
      });

      if (output != null)
        OnNewDataToSend(this, new NewDataEventArgs { Data = output });
    }
  }


  public class RaceDataProvider : LiveDataProvider
  {
    LiveRaceSelection _selection;

    public RaceDataProvider(LiveRaceSelection selection)
    {
      _selection = selection;

      _selection.Changed += OnSelectionChanged;
    }

    public override void Dispose()
    {
      _selection.Changed -= OnSelectionChanged;
    }

    public override void SendInitial()
    {
      SendCurrentRaceData();
    }

    private void OnSelectionChanged(object sender, EventArgs args)
    {
      SendCurrentRaceData();
    }

    void SendCurrentRaceData()
    {
      Race r = _selection.Race;
      RaceRun rr = _selection.RaceRun;

      Dictionary<string, string> data = new Dictionary<string, string>();
      data["type"] = r?.RaceType.ToString();
      data["run"] = rr?.Run.ToString();

      string output = null;
      Application.Current.Dispatcher.Invoke(() =>
      {
        output = JsonConversion.ConvertCurrrentRaceRun(data);
      });

      OnNewDataToSend(this, new NewDataEventArgs { Data = output });
    }
  }


}
