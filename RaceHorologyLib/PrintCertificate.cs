using iText.IO.Font;
using iText.Kernel.Font;
using iText.Kernel.Pdf;
using iText.Layout;
using iText.Layout.Element;
using iText.Layout.Properties;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Text;
using System.Text.RegularExpressions;
using static RaceHorologyLib.PrintCertificateModel;



namespace RaceHorologyLib
{
  // Make this nice
  public class PrintCertificateModel : INotifyPropertyChanged
  {
    public enum TextItemAlignment { Left = 0, Center = 2, Right = 1 };

    public class TextItem : INotifyPropertyChanged
    {
      [IgnoreDataMember]
      public double FontSizeDip
      {
        get { return Math.Round(FontSize * 96.0 / 72.0); }      // pt -> DIP
      }

      private string _text = string.Empty;
      public string Text { get { return _text; } set => SetField(ref _text, value); }

      private int _hPos;
      public int HPos { get => _hPos; set => SetField(ref _hPos, value); }

      private int _vPos;
      public int VPos { get => _vPos; set => SetField(ref _vPos, value); }

      private TextItemAlignment _alignment;
      public TextItemAlignment Alignment
      {
        get => _alignment;
        set => SetField(ref _alignment, value);
      }

      // ===== Composite font string from DB =====
      private string _font = "Segoe UI, 12";
      public string Font
      {
        get => _font;
        set
        {
          if (!SetField(ref _font, value)) return;

          // Parse into parts without causing loops:
          ParseFontString(_font, out var fam, out var bold, out var italic, out var size);
          FontFamilyName = fam;
          IsBold = bold;
          IsItalic = italic;
          FontSize = size;
        }
      }


      private bool _isBold;
      public bool IsBold
      {
        get => _isBold;
        set
        {
          if (!SetField(ref _isBold, value)) return;
          RebuildFontIfNeeded();
        }
      }

      private bool _isItalic;
      public bool IsItalic
      {
        get => _isItalic;
        set
        {
          if (!SetField(ref _isItalic, value)) return;
          RebuildFontIfNeeded();
        }
      }

      private double _fontSize = 24.0;
      public double FontSize
      {
        get { return _fontSize; }
        set
        {
          if (!SetField(ref _fontSize, value)) return;
          RebuildFontIfNeeded();
          NotifyPropertyChanged(nameof(FontSizeDip));
        }
      }

      public string FontFamilyName
      {
        get { return _fontFamilyName; }
        set
        {
          if (!SetField(ref _fontFamilyName, value)) return;
          RebuildFontIfNeeded();
        }
      }

      private string _fontFamilyName = "Segoe UI"; // Default

      private void RebuildFontIfNeeded()
      {
        var composed = ComposeFontString(FontFamilyName, IsBold, IsItalic, FontSize);
        if (string.Equals(composed, _font, System.StringComparison.Ordinal)) return;

        SetField(ref _font, composed, "Font");
      }


      // ===== Parsing/composing helpers =====
      private static void ParseFontString(string s, out string family, out bool bold, out bool italic, out double sizePt)
      {
        family = "Segoe UI"; bold = false; italic = false; sizePt = 12.0;
        if (string.IsNullOrWhiteSpace(s)) return;

        var tokens = s.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0) return;

        family = tokens[0].Trim();
        for (int i = 1; i < tokens.Length; i++)
        {
          var t = tokens[i].Trim();
          if (t.Length == 0) continue;

          // styles
          if (t.Equals("fett", System.StringComparison.OrdinalIgnoreCase)) { bold = true; continue; }
          if (t.Equals("kursiv", System.StringComparison.OrdinalIgnoreCase)) { italic = true; continue; }

          // size: accept "12", "12pt"
          if (double.TryParse(t.TrimEnd().TrimEnd('p', 't'),
                  NumberStyles.Float, CultureInfo.InvariantCulture, out var n))
          {
            sizePt = n;
          }
        }
      }

      private static string ComposeFontString(string family, bool bold, bool italic, double sizePt)
      {
        var sb = new StringBuilder();
        sb.Append(string.IsNullOrWhiteSpace(family) ? "Segoe UI" : family.Trim());
        if (bold) sb.Append(", fett");
        if (italic) sb.Append(", kursiv");
        sb.Append(", ").Append(sizePt.ToString("0.###", CultureInfo.InvariantCulture));

        return sb.ToString();
      }

      #region INotifyPropertyChanged implementation
      public event PropertyChangedEventHandler PropertyChanged;
      // This method is called by the Set accessor of each property.  
      // The CallerMemberName attribute that is applied to the optional propertyName  
      // parameter causes the property name of the caller to be substituted as an argument.  
      private void NotifyPropertyChanged([CallerMemberName] String propertyName = "")
      {
        PropertyChangedEventHandler handler = PropertyChanged;
        if (handler != null)
          handler(this, new PropertyChangedEventArgs(propertyName));
      }
      private bool SetField<T>(ref T storage, T value, [CallerMemberName] String propertyName = "")
      {
        if (EqualityComparer<T>.Default.Equals(storage, value))
          return false;

        storage = value;
        NotifyPropertyChanged(propertyName);
        return true;
      }
      #endregion


    }

    private ObservableCollection<TextItem> _textItems;
    public ObservableCollection<TextItem> TextItems { get { return _textItems; } set { _textItems = value; OnPropertyChanged(); } }


    public PrintCertificateModel()
    {
      TextItems = new ObservableCollection<TextItem>();
    }

    public static bool AreEqual(PrintCertificateModel a, PrintCertificateModel b)
    {
      if (ReferenceEquals(a, b)) return true;
      if (a == null || b == null) return false;
      if (a.TextItems.Count != b.TextItems.Count) return false;

      for (int i = 0; i < a.TextItems.Count; i++)
      {
        var itemA = a.TextItems[i];
        var itemB = b.TextItems[i];

        if (itemA.Text != itemB.Text ||
            itemA.HPos != itemB.HPos ||
            itemA.VPos != itemB.VPos ||
            itemA.Alignment != itemB.Alignment ||
            itemA.IsBold != itemB.IsBold ||
            itemA.IsItalic != itemB.IsItalic ||
            Math.Abs(itemA.FontSize - itemB.FontSize) > 0.001 ||
            itemA.FontFamilyName != itemB.FontFamilyName)
        {
          return false;
        }
      }
      return true;
    }

    public event PropertyChangedEventHandler PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string n = null)
    { var h = PropertyChanged; if (h != null) h(this, new PropertyChangedEventArgs(n)); }
  }


  public class CertificatesUtils
  {
    protected Dictionary<string, PdfFont> _fontCache;
    protected Func<string, string> _fontFileResolver;

    /// <param name="fontFileResolver">Maps a font name to the font file to embed; null uses the installed system fonts</param>
    public CertificatesUtils(Func<string, string> fontFileResolver = null)
    {
      _fontCache = new Dictionary<string, PdfFont>();
      _fontFileResolver = fontFileResolver ?? GetSystemFontFilePath;
    }

    /// <summary>
    /// Returns the path of the installed system font file for the font name, or null if not found
    /// </summary>
    public static string GetSystemFontFilePath(string fontName)
    {
      var fXC = new System.Drawing.Font(fontName, 1, FontStyle.Regular);
      var fXCFile = getSystemFontFileName(fXC);
      if (fXCFile != null)
        return @"c:\windows\fonts\" + fXCFile;
      return null;
    }

    // Taken from: https://stackoverflow.com/questions/21525377/retrieve-filename-of-a-font
    static string getSystemFontFileName(System.Drawing.Font font)
    {
      RegistryKey fonts = null;
      try
      {
        fonts = Registry.LocalMachine.OpenSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\Fonts", false);
        if (fonts == null)
        {
          fonts = Registry.LocalMachine.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Fonts", false);
          if (fonts == null)
          {
            throw new Exception("Can't find font registry database.");
          }
        }

        string suffix = "";
        if (font.Bold)
          suffix += "(?: Bold)?";
        if (font.Italic)
          suffix += "(?: Italic)?";

        var regex = new Regex(@"^(?:.+ & )?" + Regex.Escape(font.Name) + @"(?: & .+)?(?<suffix>" + suffix + @") \(TrueType\)$");

        string[] names = fonts.GetValueNames();

        string name = names.Select(n => regex.Match(n)).Where(m => m.Success).OrderByDescending(m => m.Groups["suffix"].Length).Select(m => m.Value).FirstOrDefault();

        if (name != null)
        {
          var f = fonts.GetValue(name);
          return f.ToString();
        }
        else
        {
          return null;
        }
      }
      finally
      {
        if (fonts != null)
        {
          fonts.Dispose();
        }
      }
    }

    /// <summary>
    /// For converting later to System.Windows.TextAllignment
    /// </summary>
    /// <param name="al"></param>
    /// <returns></returns>
    public static int mapAlignmentInt(TextItemAlignment al)
    {
      switch (al)
      {
        case TextItemAlignment.Left: return (int)TextAlignment.LEFT;
        case TextItemAlignment.Right: return (int)TextAlignment.RIGHT;
        case TextItemAlignment.Center: return (int)TextAlignment.CENTER;
      }
      return (int)TextAlignment.LEFT;
    }

    public static TextAlignment mapAlignment(TextItemAlignment al)
    {
      switch (al)
      {
        case TextItemAlignment.Left: return TextAlignment.LEFT;
        case TextItemAlignment.Right: return TextAlignment.RIGHT;
        case TextItemAlignment.Center: return TextAlignment.CENTER;
      }
      return TextAlignment.LEFT;
    }


    public static string MapFontFamily(string font)
    {
      var fontParts = font.Split(',');
      fontParts = Array.ConvertAll(fontParts, (f) => f.Trim());

      try
      {
        return fontParts[0];
      }


      catch (Exception)
      {
        return "Arial";
      }
    }

    public static int MapFontSize(string font)
    {
      var fontParts = font.Split(',');
      fontParts = Array.ConvertAll(fontParts, (f) => f.Trim());
      try { return int.Parse(fontParts.Last()); } catch (Exception) { return 10; }
    }

    public static bool MapIsFontItalic(string font)
    {
      var fontParts = font.Split(',');
      fontParts = Array.ConvertAll(fontParts, (f) => f.Trim());
      return fontParts.Contains("kursiv");
    }
    public static bool MapIsFontBold(string font)
    {
      var fontParts = font.Split(',');
      fontParts = Array.ConvertAll(fontParts, (f) => f.Trim());
      return fontParts.Contains("fett");
    }


    public PdfFont MapFont(string font)
    {
      var fontParts = font.Split(',');
      fontParts = Array.ConvertAll(fontParts, (f) => f.Trim());

      var fontName = fontParts[0];
      var fontSize = 1;
      try { fontSize = int.Parse(fontParts.Last()); } catch (Exception) { }

      FontStyle fontStyle = FontStyle.Regular;
      // Omit the following, since the font style does not seem to be considered correctly, using Paragraph.SetBold() / .SetItalic() instead
      //if (fontParts.Contains("kursiv"))
      //  fontStyle = fontStyle | FontStyle.Italic;
      //if (fontParts.Contains("fett"))
      //  fontStyle = fontStyle | FontStyle.Bold;

      var fontCacheKey = string.Format("{0}-{1}-{2}", fontName, fontSize, fontStyle);
      if (_fontCache.ContainsKey(fontCacheKey))
        return _fontCache[fontCacheKey];

      try
      {
        var fontFile = _fontFileResolver(fontName);
        if (fontFile != null)
        {
          var pdfFont = PdfFontFactory.CreateFont(fontFile, PdfEncodings.IDENTITY_H, PdfFontFactory.EmbeddingStrategy.FORCE_EMBEDDED, true);
          _fontCache.Add(fontCacheKey, pdfFont);
          return pdfFont;
        }
        else
          return null;
      }
      catch (iText.IO.Exceptions.IOException)
      {
        return null;
      }
    }

    public static float mmToPDFPoints(float tenthMilliMeter)
    {
      float mm = tenthMilliMeter / 10.0F;
      //PdfNumber userUnit = null;// pdf.GetFirstPage().GetPdfObject().GetAsNumber(PdfName.UserUnit);
      //float userUnitValue = userUnit == null ? 72f : userUnit.FloatValue();
      return mm * 72f / 25.4f;// Manually calculated out of page size and compared with DIN A4
    }

  }



  public class Certificates : PDFBaseRaceReport
  {
    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

    private bool _debugPdf = false;

    CertificatesUtils _utils;
    PrintCertificateModel _certificateModel;
    int _maxCertificatesPerGroup;
    bool _generateTemplate;

    internal delegate string GetterFunc(Race race, RaceResultItem rri);

    Dictionary<string, GetterFunc> _variableReplacements = new Dictionary<string, GetterFunc>();

    bool _firstPage;
    public Race Race => _race;
    public int TeamStandingSlot { get; set; }
    public bool CertificatePerScoringMember { get; set; }
    public string TeamGrouping { get; set; } = "";
    // null retains the previous grouping for external callers; empty means no grouping.
    public string IndividualGrouping { get; set; }


    public Certificates(Race race, int maxCertificatesPerGroup, bool generateTemplate = false)
      : base(race)
    {
      _certificateModel = race.GetDataModel().GetDB().GetCertificateModel(race);
      _maxCertificatesPerGroup = maxCertificatesPerGroup;
      _generateTemplate = generateTemplate;

      _variableReplacements.Add("<Vorname Name>", (rc, result) => { return certificateName(result.Participant); });
      _variableReplacements.Add("<Vorname>", (rc, result) => { return result.Participant.Firstname; });
      _variableReplacements.Add("<Nachname>", (rc, result) => { return (result.Participant.Name ?? "").ToUpper(CultureInfo.CurrentCulture); });
      _variableReplacements.Add("<Verein>", (rc, result) => { return result.Participant.Club; });
      _variableReplacements.Add("<Klasse>", (rc, result) => { return result.Participant.Class?.ToString(); });
      _variableReplacements.Add("<Gruppe>", (rc, result) => { return result.Participant.Group?.ToString(); });
      _variableReplacements.Add("<Kategorie>", (rc, result) => { return result.Participant.Sex?.PrettyName.ToString(); });
      _variableReplacements.Add("<Disziplin>", (rc, result) => { return rc.RaceType.ToString(); });
      _variableReplacements.Add("<Platz>", (rc, result) => { return result.Position.ToString(); });
      _variableReplacements.Add("<Zeit>", (rc, result) => { return result.TotalTime.ToRaceTimeString(); });
      _variableReplacements.Add("<Bewerbsdatum>", (rc, result) => { return rc.DateResultList?.ToShortDateString(); });
      _variableReplacements.Add("<Datum>", (rc, result) => { return DateTime.Now.ToShortDateString(); });
    }

    /// <summary>
    /// Maps a font name to the font file to embed; null uses the installed system fonts
    /// </summary>
    public Func<string, string> FontFileResolver { get; set; }

    public int MaxCertificatesPerGroup
    {
      get { return _maxCertificatesPerGroup; }
      set { _maxCertificatesPerGroup = value; }
    }

    protected override void GenerateImpl(PdfDocument pdf, Document document, DateTime? creationDateTime = null)
    {
      _utils = new CertificatesUtils(FontFileResolver);

      _firstPage = true;

      _document.SetMargins(0, 0, 0, 0);
      var pageSize = pdf.GetDefaultPageSize();

      if (_generateTemplate)
      {
        addCertificate(document, null);
        return;
      }

      if (TeamStandingSlot > 0)
      {
        var config = _race.RaceConfiguration.GetTeamRaceResultConfig(TeamStandingSlot);
        if (config == null) return;
        using (var provider = new TeamRaceResultViewProvider(config, TeamStandingSlot))
        {
          provider.Init(_race, _race.GetDataModel());
          provider.ChangeGrouping(TeamGrouping);
          var teams = provider.GetView().SourceCollection.OfType<TeamResultViewItem>()
            .Where(t => t.Position > 0 && t.Position <= (uint)Math.Max(0, _maxCertificatesPerGroup)
              && t.ResultCode == RunResult.EResultCode.Normal).Reverse().ToList();
          foreach (var team in teams)
          {
            if (CertificatePerScoringMember)
            {
              foreach (var member in team.RaceResults.OfType<TeamParticipantItem>().Where(m => m.Consider && m.TeamIsRanked))
                addCertificate(document, member.Original, team);
            }
            else
            {
              addCertificate(document, null, team);
            }
          }
        }
        return;
      }

      var results = PDFReport.CreateGroupedRaceView(_race.GetResultViewProvider(), IndividualGrouping);
      if (results.Groups != null)
      {
        foreach (var group in results.Groups)
        {
          System.Windows.Data.CollectionViewGroup cvGroup = group as System.Windows.Data.CollectionViewGroup;
          for (int i = Math.Min(_maxCertificatesPerGroup, cvGroup.Items.Count) - 1; i >= 0; i--)
          {
            var result = cvGroup.Items[i] as RaceResultItem;
            if (result.Position > 0)
              addCertificate(document, result);
          }
        }
      }
      else
      {
        var resultItems = results.SourceCollection.Cast<RaceResultItem>().ToList();
        for (int i = Math.Min(_maxCertificatesPerGroup, resultItems.Count) - 1; i >= 0; i--)
        {
          var result = resultItems[i] as RaceResultItem;
          if (result.Position > 0)
            addCertificate(document, result);
        }
      }
    }

    protected void addDebugMarkers(Document document)
    {
      var pageSize = document.GetPdfDocument().GetDefaultPageSize();

      document.ShowTextAligned(new Paragraph("top left"), 0, pageSize.GetHeight(), TextAlignment.LEFT, VerticalAlignment.TOP);
      document.ShowTextAligned(new Paragraph("top right"), pageSize.GetWidth(), pageSize.GetHeight(), TextAlignment.RIGHT, VerticalAlignment.TOP);
      document.ShowTextAligned(new Paragraph("bottom left"), 0, 0, TextAlignment.LEFT, VerticalAlignment.BOTTOM);
      document.ShowTextAligned(new Paragraph("bottom right"), pageSize.GetWidth(), 0, TextAlignment.RIGHT, VerticalAlignment.BOTTOM);
    }


    protected void addCertificate(Document document, RaceResultItem result, TeamResultViewItem team = null)
    {
      var pageSize = document.GetPdfDocument().GetDefaultPageSize();

      if (!_firstPage)
        document.Add(new AreaBreak(AreaBreakType.NEXT_PAGE));

      if (_debugPdf)
        addDebugMarkers(document);

      foreach (var ti in _certificateModel.TextItems)
      {
        var par = new Paragraph(replaceVariables(ti.Text, result, team));
        if (CertificatesUtils.MapIsFontBold(ti.Font))
          par.SetBold();
        if (CertificatesUtils.MapIsFontItalic(ti.Font))
          par.SetItalic();

        par.SetFontSize(CertificatesUtils.MapFontSize(ti.Font));
        var font = _utils.MapFont(ti.Font);
        if (font != null)
          par.SetFont(font);

        document.ShowTextAligned(par, CertificatesUtils.mmToPDFPoints(ti.HPos), pageSize.GetHeight() - CertificatesUtils.mmToPDFPoints(ti.VPos), CertificatesUtils.mapAlignment(ti.Alignment), VerticalAlignment.TOP);
      }

      _firstPage = false;
    }

    private static string certificateName(RaceParticipant participant)
      => string.Join(" ", new[] { participant.Firstname?.Trim(), participant.Name?.Trim().ToUpper(CultureInfo.CurrentCulture) }
        .Where(part => !string.IsNullOrEmpty(part)));

    protected string replaceVariables(string template, RaceResultItem rri, TeamResultViewItem team = null)
    {
      if (_generateTemplate)
        return template;

      string result = template;
      if (team != null)
      {
        var cfg = _race.RaceConfiguration.GetTeamRaceResultConfig(TeamStandingSlot);
        var members = team.RaceResults.OfType<TeamParticipantItem>().Where(m => m.Consider && m.TeamIsRanked).ToList();
        // Time standings use the scored total (including penalties). For points standings,
        // show the sum of actual member times only when all scoring members have one.
        TimeSpan? time = cfg.IsTimeMode ? team.TotalTime :
          cfg.Modus != PointOrTime.PlacementPointsPerRun && members.Count > 0 && members.All(m => m.Runtime.HasValue)
            ? (TimeSpan?)TimeSpan.FromTicks(members.Sum(m => m.Runtime.Value.Ticks)) : null;
        result = result.Replace("<Mannschaft>", team.Name ?? "")
          .Replace("<Mannschaftsgruppe>", team.Team?.Group?.Name ?? "")
          .Replace("<Wertung>", _race.RaceConfiguration.GetTeamStandingLabel(TeamStandingSlot))
          .Replace("<Mannschaftsmitglieder>", string.Join(", ", members.Select(m => certificateName(m.Participant))))
          .Replace("<Platz>", team.Position.ToString())
          .Replace("<Zeit>", time.HasValue ? time.ToRaceTimeString() : "")
          .Replace("<Punkte>", cfg.IsTimeMode ? "" : team.Points.ToString("0.00"));
        if (rri == null)
          result = result.Replace("<Vorname Name>", team.Name ?? "").Replace("<Vorname>", "").Replace("<Nachname>", "")
            .Replace("<Verein>", "").Replace("<Klasse>", "").Replace("<Gruppe>", team.StandingGroup?.ToString() ?? "").Replace("<Kategorie>", "");
      }
      else
        result = result.Replace("<Mannschaft>", "").Replace("<Mannschaftsgruppe>", "").Replace("<Wertung>", "")
          .Replace("<Mannschaftsmitglieder>", "").Replace("<Punkte>", rri == null || rri.Points < 0 ? "" : rri.Points.ToString("0.00"));
      foreach (var replacement in _variableReplacements)
      {
        if (result.IndexOf(replacement.Key) >= 0)
        {
          try
          {
            result = result.Replace(replacement.Key, replacement.Value(_race, rri) ?? "");
          }
          catch (Exception e)
          {
            Logger.Error(e);
          }
        }
      }
      return result;
    }

    protected override Margins getMargins() { return new Margins { Top = 0.0F, Bottom = 0.0F, Left = 0.0F, Right = 0.0F }; }

    protected override string getReportName() { return "Urkunden"; }

  }
}
