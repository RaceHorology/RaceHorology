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
using Newtonsoft.Json.Linq;
using RaceHorologyLib;
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace RaceHorologyLibTest
{
  [TestClass]
  public class LiveRelayClientTest
  {
    [TestMethod]
    public void ConnectionKey_Parse()
    {
      string keyText = LiveRelayConnectionKey.Create(new Uri("https://live.example.org/km2027/"), "secret");

      LiveRelayConnectionKey key;
      Assert.IsTrue(LiveRelayConnectionKey.TryParse("  " + keyText + "\r\n", out key));
      Assert.AreEqual("https://live.example.org/km2027/", key.EventUrl.AbsoluteUri);
      Assert.AreEqual("wss://live.example.org/km2027/api/publish", key.PublishUri.AbsoluteUri);
      Assert.AreEqual("secret", key.Token);

      // The trailing slash is required for the relative URLs of the web client
      Assert.IsTrue(LiveRelayConnectionKey.TryParse(LiveRelayConnectionKey.Create(new Uri("http://localhost:5092/km2027"), "secret"), out key));
      Assert.AreEqual("ws://localhost:5092/km2027/api/publish", key.PublishUri.AbsoluteUri);

      Assert.IsFalse(LiveRelayConnectionKey.TryParse(null, out key));
      Assert.IsFalse(LiveRelayConnectionKey.TryParse("https://live.example.org/km2027/", out key));
      Assert.IsFalse(LiveRelayConnectionKey.TryParse("rhl1_not-base64!", out key));
      Assert.IsFalse(LiveRelayConnectionKey.TryParse(LiveRelayConnectionKey.Create(new Uri("ftp://live.example.org/x/"), "secret"), out key));
      Assert.IsFalse(LiveRelayConnectionKey.TryParse(LiveRelayConnectionKey.Create(new Uri("https://live.example.org/x/"), ""), out key));
    }

    /// <summary>
    /// The key is stored encrypted per race in the event file; a key that cannot be decrypted (other PC) is kept until replaced
    /// </summary>
    [TestMethod]
    public void Settings_KeyIsEncryptedPerRace()
    {
      var dm = createDataModel();
      var db = dm.GetDB();
      Race race = dm.GetCurrentRace();
      Race otherRace = dm.AddRace(new Race.RaceProperties { RaceType = Race.ERaceType.Slalom, Runs = 2 });
      string keyText = LiveRelayConnectionKey.Create(new Uri("https://live.example.org/km2027/"), "secret");

      new LiveRelaySettings { Enabled = true, ConnectionKey = keyText }.Save(db, race);

      Assert.AreNotEqual(keyText, db.GetKeyValue("LiveServer_GiantSlalom_ConnectionKey"));
      Assert.IsFalse(db.GetKeyValue("LiveServer_GiantSlalom_ConnectionKey").Contains(keyText.Substring(5, 20)));
      Assert.AreEqual("https://live.example.org/km2027/", db.GetKeyValue("LiveServer_GiantSlalom_ViewerUrl"));

      var loaded = LiveRelaySettings.Load(db, race);
      Assert.IsTrue(loaded.Enabled);
      Assert.AreEqual(keyText, loaded.ConnectionKey);
      Assert.IsFalse(loaded.ConnectionKeyUnreadable);

      var other = LiveRelaySettings.Load(db, otherRace);
      Assert.IsFalse(other.Enabled);
      Assert.AreEqual("", other.ConnectionKey);

      // Encrypted by another Windows user
      db.StoreKeyValue("LiveServer_GiantSlalom_ConnectionKey", Convert.ToBase64String(new byte[] { 1, 2, 3, 4 }));
      loaded = LiveRelaySettings.Load(db, race);
      Assert.IsTrue(loaded.ConnectionKeyUnreadable);
      Assert.AreEqual("", loaded.ConnectionKey);
      Assert.AreEqual("https://live.example.org/km2027/", loaded.ViewerUrl);

      loaded.Enabled = false;
      loaded.Save(db, race);
      Assert.AreEqual(Convert.ToBase64String(new byte[] { 1, 2, 3, 4 }), db.GetKeyValue("LiveServer_GiantSlalom_ConnectionKey"));
      Assert.AreEqual("https://live.example.org/km2027/", db.GetKeyValue("LiveServer_GiantSlalom_ViewerUrl"));

      loaded.ClearConnectionKey();
      loaded.Save(db, race);
      Assert.AreEqual("", db.GetKeyValue("LiveServer_GiantSlalom_ConnectionKey"));
      Assert.AreEqual("", db.GetKeyValue("LiveServer_GiantSlalom_ViewerUrl"));
    }


    /// <summary>
    /// One link per race: the race run follows the current race run only while the race is the current one, and
    /// requests for other races are answered with the data of the bound race
    /// </summary>
    [TestMethod]
    public void FixedRaceSelection_StaysWithItsRace()
    {
      var dm = createDataModel();
      Race race = dm.GetCurrentRace();
      Race otherRace = dm.AddRace(new Race.RaceProperties { RaceType = Race.ERaceType.Slalom, Runs = 1 });

      using (var selection = new FixedRaceSelection(dm, race))
      {
        int changes = 0;
        selection.Changed += (s, e) => changes++;
        Assert.AreSame(race.GetRun(0), selection.RaceRun);

        dm.SetCurrentRaceRun(race.GetRun(1));
        Assert.AreSame(race.GetRun(1), selection.RaceRun);
        Assert.AreEqual(1, changes);

        dm.SetCurrentRace(otherRace);
        dm.SetCurrentRaceRun(otherRace.GetRun(0));
        Assert.AreSame(race, selection.Race);
        Assert.AreSame(race.GetRun(1), selection.RaceRun, "last run of the race");
        Assert.AreEqual(1, changes);

        string metadataOfRace = LiveDataApi.GetResponse(dm, "/api/v0.1/races/0/metadata");
        Assert.AreNotEqual(metadataOfRace, LiveDataApi.GetResponse(dm, "/api/v0.1/races/1/metadata"));
        Assert.AreEqual(metadataOfRace, LiveDataApi.GetResponse(dm, "/api/v0.1/races//metadata", selection));
        Assert.AreEqual(metadataOfRace, LiveDataApi.GetResponse(dm, "/api/v0.1/races/1/metadata", selection));
      }
    }


    /// <summary>
    /// Plays the external live server with an HttpListener
    /// </summary>
    class TestRelay : IDisposable
    {
      readonly HttpListener _listener = new HttpListener();
      public int Port { get; }
      public string AuthorizationHeader { get; private set; }
      public string RequestPath { get; private set; }
      public WebSocket Socket { get; private set; }
      public ConcurrentQueue<JObject> Received { get; } = new ConcurrentQueue<JObject>();

      public TestRelay(HttpStatusCode? rejectWith = null)
      {
        var tcp = new TcpListener(IPAddress.Loopback, 0);
        tcp.Start();
        Port = ((IPEndPoint)tcp.LocalEndpoint).Port;
        tcp.Stop();

        _listener.Prefixes.Add(string.Format("http://localhost:{0}/", Port));
        _listener.Start();
        Task.Run(() => acceptAsync(rejectWith));
      }

      public LiveRelayConnectionKey Key
      {
        get
        {
          LiveRelayConnectionKey key;
          LiveRelayConnectionKey.TryParse(LiveRelayConnectionKey.Create(new Uri(string.Format("http://localhost:{0}/km2027/", Port)), "secret-token"), out key);
          return key;
        }
      }

      async Task acceptAsync(HttpStatusCode? rejectWith)
      {
        var context = await _listener.GetContextAsync();
        AuthorizationHeader = context.Request.Headers["Authorization"];
        RequestPath = context.Request.Url.AbsolutePath;
        if (rejectWith != null)
        {
          context.Response.StatusCode = (int)rejectWith.Value;
          context.Response.Close();
          return;
        }

        var wsContext = await context.AcceptWebSocketAsync(null);
        Socket = wsContext.WebSocket;

        var buffer = new byte[64 * 1024];
        while (Socket.State == WebSocketState.Open)
        {
          using (var ms = new MemoryStream())
          {
            WebSocketReceiveResult result;
            do
            {
              result = await Socket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
              ms.Write(buffer, 0, result.Count);
            } while (!result.EndOfMessage);

            if (result.MessageType == WebSocketMessageType.Close)
              return;
            if (result.MessageType == WebSocketMessageType.Binary)
              Received.Enqueue(JObject.Parse(LiveRelayClient.Decompress(ms.ToArray())));
          }
        }
      }

      public void Send(string json)
      {
        Socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)), WebSocketMessageType.Text, true, CancellationToken.None).Wait();
      }

      public bool HasReceived(Func<JObject, bool> predicate)
      {
        return Received.Any(predicate);
      }

      public void Dispose()
      {
        _listener.Close();
      }
    }

    static AppDataModel createDataModel()
    {
      if (System.Windows.Application.Current == null)
        new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };

      var dm = new AppDataModel(new DummyDataBase(".", false));
      Race race = dm.AddRace(new Race.RaceProperties { RaceType = Race.ERaceType.GiantSlalom, Runs = 2 });
      dm.SetCurrentRace(race);
      dm.SetCurrentRaceRun(race.GetRun(0));
      return dm;
    }


    [TestMethod]
    public void Client_PublishesLiveDataAndAnswersRequests()
    {
      var dm = createDataModel();
      using (var relay = new TestRelay())
      using (var client = new LiveRelayClient(dm, dm.GetCurrentRace(), relay.Key))
      {
        client.Start();

        Assert.IsTrue(DSVAlpin2HTTPServerTest.pumpUntil(() => client.State == LiveRelayState.Connected), "connected");
        Assert.AreEqual("Bearer secret-token", relay.AuthorizationHeader);
        Assert.AreEqual("/km2027/api/publish", relay.RequestPath);

        // The current state is sent right after connecting
        Assert.IsTrue(DSVAlpin2HTTPServerTest.pumpUntil(() =>
          relay.HasReceived(m => (string)m["op"] == "live" && (string)m["data"]["type"] == "currentracerun")
          && relay.HasReceived(m => (string)m["op"] == "live" && (string)m["data"]["type"] == "raceresult")), "initial live data");

        // REST requests are answered with the same data as the built-in web server
        relay.Send("{\"op\":\"get\",\"id\":7,\"path\":\"/api/v0.1/races//metadata\"}");
        Assert.IsTrue(DSVAlpin2HTTPServerTest.pumpUntil(() => relay.HasReceived(m => (string)m["op"] == "response")), "response");
        var response = relay.Received.First(m => (string)m["op"] == "response");
        Assert.AreEqual(7, (int)response["id"]);
        Assert.AreEqual(LiveDataApi.GetResponse(dm, "/api/v0.1/races//metadata"), (string)response["body"]);

        relay.Send("{\"op\":\"stats\",\"viewers\":12}");
        Assert.IsTrue(DSVAlpin2HTTPServerTest.pumpUntil(() => client.Viewers == 12), "viewer count");

        // Another instance took over the event: no further attempts
        relay.Socket.CloseOutputAsync((WebSocketCloseStatus)LiveRelayClient.CloseStatusReplaced, "replaced", CancellationToken.None).Wait();
        Assert.IsTrue(DSVAlpin2HTTPServerTest.pumpUntil(() => client.State == LiveRelayState.Replaced), "replaced");
      }
    }

    /// <summary>
    /// A server that accepts the connection but never answers the handshake must not block the client forever
    /// </summary>
    [TestMethod]
    public void Client_UnansweredHandshake_TimesOut()
    {
      var dm = createDataModel();
      var listener = new TcpListener(IPAddress.Loopback, 0);
      listener.Start();
      try
      {
        LiveRelayConnectionKey key;
        LiveRelayConnectionKey.TryParse(LiveRelayConnectionKey.Create(new Uri(string.Format("http://127.0.0.1:{0}/km2027/", ((IPEndPoint)listener.LocalEndpoint).Port)), "secret"), out key);
        using (var client = new LiveRelayClient(dm, dm.GetCurrentRace(), key))
        {
          client.Start();
          Assert.IsTrue(DSVAlpin2HTTPServerTest.pumpUntil(() => client.State == LiveRelayState.Disconnected, 25000), "state: " + client.State);
          StringAssert.Contains(client.StatusMessage, "Der Server antwortet nicht.");
        }
      }
      finally
      {
        listener.Stop();
      }
    }

    /// <summary>
    /// The settings are stored per race type and survive the deletion of the race
    /// </summary>
    [TestMethod]
    public void Manager_StartsClientOfRecreatedRace()
    {
      var dm = createDataModel();
      Race race = dm.GetCurrentRace();
      using (var relay = new TestRelay())
      {
        string keyText = LiveRelayConnectionKey.Create(relay.Key.EventUrl, relay.Key.Token);
        new LiveRelaySettings { Enabled = true, ConnectionKey = keyText }.Save(dm.GetDB(), race);

        using (var manager = new LiveRelayManager(dm))
        {
          Assert.IsNotNull(manager.Get(race));

          dm.RemoveRace(race);
          Assert.IsNull(manager.Get(race));

          Race recreated = dm.AddRace(new Race.RaceProperties { RaceType = Race.ERaceType.GiantSlalom, Runs = 2 });
          Assert.IsNotNull(manager.Get(recreated));
        }
      }
    }

    [TestMethod]
    public void Client_RejectedKey_IsReported()
    {
      var dm = createDataModel();
      using (var relay = new TestRelay(HttpStatusCode.Unauthorized))
      using (var client = new LiveRelayClient(dm, dm.GetCurrentRace(), relay.Key))
      {
        client.Start();
        Assert.IsTrue(DSVAlpin2HTTPServerTest.pumpUntil(() => client.State == LiveRelayState.Unauthorized), "unauthorized, state: " + client.State + " " + client.StatusMessage);

        client.Stop();
        Assert.AreEqual(LiveRelayState.Stopped, client.State);
      }
    }
  }
}
