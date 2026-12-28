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

using iText.IO.Font;
using iText.IO.Image;
using iText.Kernel.Colors;
using iText.Kernel.Events;
using iText.Kernel.Font;
using iText.Kernel.Geom;
using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Canvas;
using iText.Kernel.Pdf.Xobject;
using iText.Layout;
using iText.Layout.Borders;
using iText.Layout.Element;
using iText.Layout.Layout;
using iText.Layout.Properties;
using iText.Layout.Renderer;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using WebSocketSharp;

namespace RaceHorologyLib
{

  public interface IPDFReport
  {
    void Generate(Stream stream, DateTime? creationDateTime = null);

    string ProposeFilePath();
  }


  public static class IPdfReportUtils
  {
    static public void Generate(this IPDFReport report, string filePath, DateTime? creationDateTime = null)
    {
      using (var mStream = new MemoryStream())
      {
        report.Generate(mStream, creationDateTime);
        using (var ms2 = new MemoryStream(mStream.ToArray(), false))
        {
          using (var fStream = new FileStream(filePath, FileMode.Create))
          {
            ms2.WriteTo(fStream);
            fStream.Close();
          }
        }
      }
    }
  }



  public enum RHFont { Normal, Bold, Oblique };

  public class PDFHelper
  {
    AppDataModel _dm;

    protected List<string> _resourcePaths;
    protected string _fontPath;
    protected Dictionary<string, PdfFont> _fontCache;

    static bool s_rhFontsRegistered = false; // Flag indicating whethe the fonts have already been registered


    public PDFHelper(AppDataModel dm)
    {
      _dm = dm;

      calcResourcePaths();
      _fontCache = new Dictionary<string, PdfFont>();
    }


    static public Color ColorRHFG1 { get; } = new DeviceRgb(0x3f, 0x43, 0x4b);
    static public Color ColorRHFG2 { get; } = new DeviceRgb(0x66, 0x75, 0x83);
    static public Color ColorRHFG3 { get; } = new DeviceRgb(0x8b, 0x9f, 0xaf);
    static public Color ColorRHFG4 { get; } = new DeviceRgb(0xb8, 0xc9, 0xd6);
    static public Color ColorRHBG1 { get; } = new DeviceRgb(0xf8, 0xfa, 0xf7);
    static public Color ColorRHBG2 { get; } = new DeviceRgb(0xef, 0xf5, 0xf0);
    static public Color ColorRHBG3 { get; } = new DeviceRgb(0xea, 0xf1, 0xea);
    static public Color ColorRHBG4 { get; } = new DeviceRgb(0xe6, 0xee, 0xe5);

    static public float SolidBorderThick { get; } = 0.5F;
    static public float SolidBorderThin { get; } = 0.1F;


    public Image GetImage(string filenameWOExt)
    {
      try
      {
        Image img = null;

        string foundResource = null;
        foundResource = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceNames().FirstOrDefault(x => x.StartsWith("RaceHorologyLib.resources.pdf." + filenameWOExt));
        if (foundResource != null)
        {
          byte[] ReadFully(Stream input)
          {
            using (MemoryStream ms = new MemoryStream())
            {
              input.CopyTo(ms);
              return ms.ToArray();
            }
          }

          var stream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(foundResource);
          img = new Image(ImageDataFactory.Create(ReadFully(stream)));
        }

        if (img == null)
        {
          string imgPath = FindImage(filenameWOExt);
          if (!string.IsNullOrEmpty(imgPath))
            img = new Image(ImageDataFactory.Create(imgPath));
        }

        return img;
      }
      catch (Exception /*e*/)
      {
        throw new Exception(string.Format("cannot load image {0}", filenameWOExt));
      }
    }


    protected void calcResourcePaths()
    {
      List<string> paths = new List<string>();
      paths.Add(_dm.GetDB().GetDBPathDirectory());
      paths.Add(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location), @"resources\pdf"));

      _resourcePaths = paths;

      _fontPath = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location), @"resources");
    }

    protected virtual void ensureFontsRegistered()
    {
      if (!s_rhFontsRegistered)
      {
        s_rhFontsRegistered = true;
        FontProgramFactory.RegisterFont(System.IO.Path.Combine(_fontPath, "FreeSans.ttf"), "rhfont");
        FontProgramFactory.RegisterFont(System.IO.Path.Combine(_fontPath, "FreeSansBold.ttf"), "rhfontBold");
        FontProgramFactory.RegisterFont(System.IO.Path.Combine(_fontPath, "FreeSansOblique.ttf"), "rhfontOblique");
      }
    }

    public PdfFont GetFont(RHFont font)
    {
      ensureFontsRegistered();
      var fontNam = fontName(font);
      if (_fontCache.ContainsKey(fontNam))
        return _fontCache[fontNam];

      var f = PdfFontFactory.CreateRegisteredFont(fontNam, PdfEncodings.IDENTITY_H, PdfFontFactory.EmbeddingStrategy.FORCE_EMBEDDED);
      _fontCache.Add(fontNam, f);
      return f;
    }

    private string fontName(RHFont font)
    {
      switch (font)
      {
        case RHFont.Normal: return "rhfont";
        case RHFont.Bold: return "rhfontBold";
        case RHFont.Oblique: return "rhfontOblique";
      }
      throw new Exception("unknown font");
    }


    public string FindImage(string filenameWOExt)
    {
      foreach (var resDir in _resourcePaths)
      {
        try
        {
          var files = Directory.GetFiles(resDir, string.Format("{0}.*", filenameWOExt));
          if (files.Length > 0)
            return files[0];
        }
        catch (System.IO.DirectoryNotFoundException)
        {
          continue;
        }
      }
      return null;
    }

  }

  public static class PDFHelperExt
  {
    public static Cell ConfigureHeaderCell(this Cell cell)
    {
      cell
        .SetBackgroundColor(PDFHelper.ColorRHFG1)
        .SetFontColor(ColorConstants.WHITE)
        .SetBorderTop(new SolidBorder(PDFHelper.SolidBorderThick))
        .SetBorderBottom(new SolidBorder(PDFHelper.SolidBorderThick))
        ;
      return cell;
    }

  }

  public struct Margins
  {
    public float Top;
    public float Left;
    public float Right;
    public float Bottom;
  }

  public class ReportHeader : IEventHandler
  {
    PdfDocument _pdfDoc;
    Document _doc;
    PDFHelper _pdfHelper;
    Race _race;
    string _listName;
    Margins _pageMargins;

    string _header1;
    bool _debugAreas = false;
    float _height = 0;
    Image _banner;
    float _bannerHeight = 0F;

    bool _displayDSVLogo = false;
    string _headline;
    string _standingRule;
    Image _logo1;
    Image _logo2;
    Image _logoDSV;
    Image _logoRH;


    // TODO_REFEREE: Split Referee Report
    public ReportHeader(PdfDocument pdfDoc, Document doc, PDFHelper pdfHelper, Race race, string listName, Margins pageMargins, bool displayBanner = true, bool displayDSVLogo = false, string headline = "", string standingRule = null)
    {
      _pdfDoc = pdfDoc;
      _doc = doc;
      _pdfHelper = pdfHelper;
      _race = race;
      _listName = listName;
      _pageMargins = pageMargins;
      _displayDSVLogo = displayDSVLogo;
      _headline = headline;
      _standingRule = standingRule;
      var pageSize = PageSize.A4; // Assumption

      _banner = displayBanner ? _pdfHelper.GetImage("Banner1") : null;
      if (_banner != null)
        _bannerHeight = (pageSize.GetWidth() - _pageMargins.Left - _pageMargins.Right) * _banner.GetImageHeight() / _banner.GetImageWidth();

      _logo1 = _pdfHelper.GetImage("Logo1");
      _logo2 = _pdfHelper.GetImage("Logo2");
      _logoDSV = _pdfHelper.GetImage("DSV_Logo");
      _logoRH = _pdfHelper.GetImage("LogoRHShortM");

      calculateHeader();
      calculateHeight();
    }


    public float Height { get { return _height; } }

    private void calculateHeight()
    {

      Table tableHeader = createHeaderTable();

      var pageSize = PageSize.A4; // Assumption
      float tableWidth = pageSize.GetWidth() - _pageMargins.Left - _pageMargins.Right;
      var result = tableHeader.CreateRendererSubTree().SetParent(_doc.GetRenderer()).Layout(new LayoutContext(new LayoutArea(1, new Rectangle(0, 0, tableWidth, 10000.0F))));
      float tableHeight = result.GetOccupiedArea().GetBBox().GetHeight();

      _height = _bannerHeight + tableHeight + 0;
    }


    private void calculateHeader()
    {
      _header1 = _race.Description + "\n\n" + _listName;
    }

    public virtual void HandleEvent(Event @event)
    {
      PdfDocumentEvent docEvent = (PdfDocumentEvent)@event;
      PdfDocument pdfDoc = docEvent.GetDocument();
      PdfPage page = docEvent.GetPage();

      Rectangle pageSize = page.GetPageSize();
      PdfCanvas pdfCanvas = new PdfCanvas(page.NewContentStreamBefore(), page.GetResources(), pdfDoc);

      // Header
      if (_banner != null)
      {
        Rectangle areaBanner = new Rectangle(
          pageSize.GetLeft() + _pageMargins.Left, pageSize.GetTop() - _pageMargins.Top - _bannerHeight,
          pageSize.GetWidth() - _pageMargins.Left - _pageMargins.Right, _bannerHeight);
        Canvas canvas = new Canvas(pdfCanvas, areaBanner).Add(_banner);

        if (_debugAreas)
          pdfCanvas.SetStrokeColor(ColorConstants.RED)
                   .SetLineWidth(0.5f)
                   .Rectangle(areaBanner)
                   .Stroke();
      }


      Table tableHeader = createHeaderTable();

      float tableWidth = pageSize.GetWidth() - _pageMargins.Left - _pageMargins.Right;
      var result = tableHeader.CreateRendererSubTree().SetParent(_doc.GetRenderer()).Layout(new LayoutContext(new LayoutArea(1, new Rectangle(0, 0, tableWidth, 10000.0F))));
      float tableHeight = result.GetOccupiedArea().GetBBox().GetHeight();
      tableHeight = tableHeight * 1.02F;

      Rectangle rectTable = new Rectangle(
        pageSize.GetLeft() + _pageMargins.Left, pageSize.GetTop() - _pageMargins.Top - _bannerHeight - tableHeight,
        tableWidth, tableHeight);

      new Canvas(pdfCanvas, rectTable)
              .Add(tableHeader);

      pdfCanvas.Release();
      return;
    }

    Table createHeaderTable()
    {
      float[] cols = { 15.0F, 70.0F, 15.0F };
      Table tableHeader = new Table(UnitValue.CreatePercentArray(cols));
      tableHeader.SetWidth(UnitValue.CreatePercentValue(100));
      //.SetPaddingBottom(0)
      //.SetMarginBottom(0);

      if (_debugAreas)
        tableHeader.SetBorder(new SolidBorder(ColorConstants.RED, 1));


      float padding = 1F;
      float maxHeightCol1 = 56.0F;
      float maxHeightCol2 = 30.0F;
      int fontSizeTitle = 16;
      int fontSizeHeadLine = 14;
      int fontSizeNormal = 10;

      if (_logoDSV != null && _displayDSVLogo == true)
        tableHeader.AddCell(new Cell()
            .SetTextAlignment(TextAlignment.LEFT)
            .SetVerticalAlignment(VerticalAlignment.MIDDLE)
            //.SetMaxHeight(maxHeightCol1)
            .SetBorder(Border.NO_BORDER)
            .SetBorderTop(new SolidBorder(PDFHelper.SolidBorderThick))
            .SetBorderBottom(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThin))
            .SetPadding(padding)
            .SetFont(_pdfHelper.GetFont(RHFont.Bold))
            .Add(_logoDSV.SetMaxHeight(maxHeightCol1 * 0.8F).SetMaxWidth(75)));
      else if (_logo1 != null)
        tableHeader.AddCell(new Cell()
          .SetTextAlignment(TextAlignment.LEFT)
          .SetVerticalAlignment(VerticalAlignment.MIDDLE)
          //.SetMaxHeight(maxHeightCol1)
          .SetBorder(Border.NO_BORDER)
          .SetBorderTop(new SolidBorder(PDFHelper.SolidBorderThick))
          .SetBorderBottom(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThin))
          .SetPadding(padding)
          .SetFont(_pdfHelper.GetFont(RHFont.Bold))
          .Add(_logo1.SetMaxHeight(maxHeightCol1)));
      else
        tableHeader.AddCell(new Cell()
        .SetBorder(Border.NO_BORDER)
        .SetBorderTop(new SolidBorder(PDFHelper.SolidBorderThick))
        .SetBorderBottom(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThin)));



      if (!string.IsNullOrEmpty(_headline) && _displayDSVLogo == true)
        tableHeader.AddCell(new Cell()
          .SetTextAlignment(TextAlignment.CENTER)
          .SetVerticalAlignment(VerticalAlignment.MIDDLE)
          .SetBorder(Border.NO_BORDER)
          .SetBorderTop(new SolidBorder(PDFHelper.SolidBorderThick))
          .SetBorderBottom(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThin))
          .SetPadding(padding)
          .SetFont(_pdfHelper.GetFont(RHFont.Bold))
          .SetFontSize(fontSizeHeadLine)
          .Add(new Paragraph(_headline)));
      else if (!string.IsNullOrEmpty(_race.Description))
        // Race Titles
        tableHeader.AddCell(new Cell()
          .SetTextAlignment(TextAlignment.CENTER)
          .SetVerticalAlignment(VerticalAlignment.MIDDLE)
          .SetBorder(Border.NO_BORDER)
          .SetBorderTop(new SolidBorder(PDFHelper.SolidBorderThick))
          .SetBorderBottom(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThin))
          .SetPadding(padding)
          .SetFont(_pdfHelper.GetFont(RHFont.Bold))
          .SetFontSize(fontSizeTitle)
          .Add(new Paragraph(_race.Description)));

      else
        tableHeader.AddCell(new Cell()
          .SetBorder(Border.NO_BORDER)
          .SetBorderTop(new SolidBorder(PDFHelper.SolidBorderThick))
          .SetBorderBottom(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThin)));

      if (_logoRH != null)
        tableHeader.AddCell(new Cell()
          .SetTextAlignment(TextAlignment.RIGHT)
          .SetHorizontalAlignment(HorizontalAlignment.RIGHT)
          .SetVerticalAlignment(VerticalAlignment.MIDDLE)
          .SetBorder(Border.NO_BORDER)
          .SetBorderTop(new SolidBorder(PDFHelper.SolidBorderThick))
          .SetBorderBottom(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThin))
          .SetPadding(padding)
          .SetFont(_pdfHelper.GetFont(RHFont.Bold))
          .Add(_logoRH.SetMaxHeight(maxHeightCol1 * 0.8F)));
      else
        tableHeader.AddCell(new Cell()
          .SetBorder(Border.NO_BORDER)
          .SetBorderTop(new SolidBorder(PDFHelper.SolidBorderThick))
          .SetBorderBottom(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThin)));


      //Second line not in referee report
      if (!_displayDSVLogo)
      {
        // Second row
        if (_logo2 != null)
        {
          tableHeader.AddCell(new Cell()
              .SetTextAlignment(TextAlignment.LEFT)
              .SetVerticalAlignment(VerticalAlignment.MIDDLE)

              .SetBorder(Border.NO_BORDER)
              .SetBorderBottom(new SolidBorder(PDFHelper.SolidBorderThick))
              .SetPadding(padding)
              .SetFont(_pdfHelper.GetFont(RHFont.Bold))
              .Add(_logo2.SetMaxHeight(maxHeightCol2)));
        }
        else
          tableHeader.AddCell(new Cell()
              .SetBorder(Border.NO_BORDER)
              .SetBorderBottom(new SolidBorder(PDFHelper.SolidBorderThick)));

        // List Name
        tableHeader.AddCell(new Cell()
            .SetTextAlignment(TextAlignment.CENTER)
            .SetVerticalAlignment(VerticalAlignment.MIDDLE)
            .SetBorder(Border.NO_BORDER)
            .SetBorderBottom(new SolidBorder(PDFHelper.SolidBorderThick))
            .SetPadding(padding)
            .SetFont(_pdfHelper.GetFont(RHFont.Bold))
            .SetFontSize(fontSizeTitle)
            .Add(new Paragraph(_listName)));

        // Race Date & Time
        tableHeader.AddCell(new Cell()
            .SetTextAlignment(TextAlignment.RIGHT)
            .SetVerticalAlignment(VerticalAlignment.TOP)
            .SetBorder(Border.NO_BORDER)
            .SetBorderBottom(new SolidBorder(PDFHelper.SolidBorderThick))
            .SetPadding(padding)
            .SetFont(_pdfHelper.GetFont(RHFont.Normal))
            .SetFontSize(fontSizeNormal)
            .Add(new Paragraph(_race.DateResultList?.ToShortDateString() + "\n" + (_race.AdditionalProperties?.Location ?? ""))));
      }

      if (!string.IsNullOrEmpty(_standingRule))
        tableHeader.AddCell(new Cell(1, 3).SetBorder(Border.NO_BORDER)
          .SetTextAlignment(TextAlignment.CENTER).SetFont(_pdfHelper.GetFont(RHFont.Normal))
          .SetFontSize(fontSizeNormal).SetPadding(2).Add(new Paragraph(_standingRule)));

      return tableHeader
                .SetTextAlignment(TextAlignment.CENTER)
                .SetVerticalAlignment(VerticalAlignment.MIDDLE)
                .SetFont(_pdfHelper.GetFont(RHFont.Normal)).SetFontSize(10);
    }
  }

  public class ReportFooter : IEventHandler
  {
    PdfDocument _pdfDoc;
    Document _doc;
    PDFHelper _pdfHelper;
    Race _race;
    string _listName;
    Margins _pageMargins;
    DateTime _creationDateTime;

    string _footerVersion;
    string _footerWebsite;
    string _footerCopyright;
    bool _debugAreas = false;
    float _height = 0F;
    Image _banner;
    float _bannerHeight = 0;
    Image _logoRH;
    bool _isRefereeReport;

    public ReportFooter(PdfDocument pdfDoc, Document doc, PDFHelper pdfHelper, Race race, string listName, Margins pageMargins, DateTime creationDateTime, bool displayBanner = true, bool isRefereeReport = false)
    {
      _pdfDoc = pdfDoc;
      _doc = doc;
      _pdfHelper = pdfHelper;
      _race = race;
      _listName = listName;
      _pageMargins = pageMargins; // new Margins { Top = 0, Bottom = 0, Left = 24.0F, Right = 24.0F };
      _creationDateTime = creationDateTime;
      _isRefereeReport = isRefereeReport;

      var pageSize = PageSize.A4; // Assumption


      _banner = displayBanner ? _pdfHelper.GetImage("Banner2") : null;
      if (_banner != null)
        _bannerHeight = (pageSize.GetWidth() - _pageMargins.Left - _pageMargins.Right) * _banner.GetImageHeight() / _banner.GetImageWidth();

      _logoRH = _pdfHelper.GetImage("LogoRH");

      calculateFooter();
      calculateHeight();
    }

    public float Height { get { return _height; } }


    private void calculateHeight()
    {

      Table tableFooter = createFooterTable(1);

      var pageSize = PageSize.A4; // Assumption
      float tableWidth = pageSize.GetWidth() - _pageMargins.Left - _pageMargins.Right;
      var result = tableFooter.CreateRendererSubTree().SetParent(_doc.GetRenderer()).Layout(new LayoutContext(new LayoutArea(1, new Rectangle(0, 0, tableWidth, 10000.0F))));
      float tableHeight = result.GetOccupiedArea().GetBBox().GetHeight() - 3.0F;

      if (_isRefereeReport)
      {
        _height = 0;
      }
      else
      {
        _height = _bannerHeight + tableHeight + 0;
      }
    }


    private void calculateFooter()
    {
      Assembly assembly = Assembly.GetEntryAssembly();
      if (assembly == null)
        assembly = Assembly.GetExecutingAssembly();

      if (assembly != null)
      {
        FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(assembly.Location);
        var companyName = fvi.CompanyName;
        var productName = fvi.ProductName;
        var copyrightYear = fvi.LegalCopyright;
        var productVersion = fvi.ProductVersion;

        _footerVersion = (productVersion == "0.0.0.0") ? "" : "Version " + productVersion;
        _footerWebsite = "www.race-horology.com";
        _footerCopyright = string.Format("{1} by {2}\n{0}", _footerVersion, copyrightYear, companyName);
      }
      else
        _footerVersion = _footerWebsite = _footerCopyright = "";

    }


    public virtual void HandleEvent(Event @event)
    {
      //Don't add at referre report
      if (_isRefereeReport == false)
      {
        PdfDocumentEvent docEvent = (PdfDocumentEvent)@event;
        PdfDocument pdfDoc = docEvent.GetDocument();
        PdfPage page = docEvent.GetPage();

        int pageNumber = pdfDoc.GetPageNumber(page);
        Rectangle pageSize = page.GetPageSize();
        PdfCanvas pdfCanvas = new PdfCanvas(page.NewContentStreamBefore(), page.GetResources(), pdfDoc);

        // Footer
        if (_banner != null)
        {
          Rectangle area3 = new Rectangle(
              pageSize.GetLeft() + _pageMargins.Left,
              pageSize.GetBottom() + _pageMargins.Bottom,
              pageSize.GetWidth() - _pageMargins.Left - _pageMargins.Right,
              _bannerHeight);
          Canvas canvas = new Canvas(pdfCanvas, area3).Add(_banner);

          if (_debugAreas)
            pdfCanvas.SetStrokeColor(ColorConstants.RED)
                        .SetLineWidth(0.5f)
                        .Rectangle(area3)
                        .Stroke();
        }


        Table tableFooter = createFooterTable(pageNumber);

        float tableWidth = pageSize.GetWidth() - _pageMargins.Left - _pageMargins.Right;
        var result = tableFooter.CreateRendererSubTree().SetParent(_doc.GetRenderer()).Layout(new LayoutContext(new LayoutArea(1, new Rectangle(0, 0, tableWidth, 10000.0F))));
        float tableHeight = result.GetOccupiedArea().GetBBox().GetHeight();

        Rectangle rectTable = new Rectangle(
            pageSize.GetLeft() + _pageMargins.Left, pageSize.GetBottom() + _pageMargins.Bottom + _bannerHeight,
            tableWidth, tableHeight);

        new Canvas(pdfCanvas, rectTable).SetBorder(new SolidBorder(ColorConstants.GREEN, 1)).SetBackgroundColor(ColorConstants.GRAY)
                .Add(tableFooter
                    );


        pdfCanvas.Release();

      }
    }


    Table createFooterTable(int pageNumber)
    {
      Table tableFooter = new Table(UnitValue.CreatePercentArray(new float[] { 2.0F, 3.0F, 2.0F }));
      tableFooter.SetWidth(UnitValue.CreatePercentValue(100))
        .SetPadding(0)
        .SetMargin(0).SetVerticalBorderSpacing(0);

      if (_debugAreas)
        tableFooter.SetBorder(new SolidBorder(ColorConstants.RED, 1));

      float padding = 1F;

      Paragraph parPage = new Paragraph(string.Format("Seite {0}", pageNumber));
      if (string.IsNullOrEmpty(_race.RaceNumber))
        tableFooter.AddCell(new Cell()
          .SetTextAlignment(TextAlignment.LEFT)
          .SetBorder(Border.NO_BORDER)
          .SetBorderBottom(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThick))
          .SetPadding(padding)
          .SetFont(_pdfHelper.GetFont(RHFont.Bold)));
      else
        tableFooter.AddCell(new Cell()
          .SetTextAlignment(TextAlignment.LEFT)
          .SetBorder(Border.NO_BORDER)
          .SetBorderBottom(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThick))
          .SetPadding(padding)
          .SetFont(_pdfHelper.GetFont(RHFont.Bold))
          .Add(new Paragraph(string.Format("Bewerbsnummer: {0}", _race.RaceNumber))));

      tableFooter.AddCell(new Cell()
        .SetTextAlignment(TextAlignment.CENTER)
        .SetBorder(Border.NO_BORDER)
        .SetBorderBottom(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThick))
        .SetPadding(padding)
        .SetFont(_pdfHelper.GetFont(RHFont.Bold))
        .Add(new Paragraph("")));

      tableFooter.AddCell(new Cell()
        .SetTextAlignment(TextAlignment.RIGHT)
        .SetBorder(Border.NO_BORDER)
        .SetBorderBottom(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThick))
        .SetPadding(padding)
        .SetFont(_pdfHelper.GetFont(RHFont.Bold))
        .Add(parPage));


      float middleHeight = 35.0F;
      tableFooter.AddCell(new Cell()
        .SetTextAlignment(TextAlignment.LEFT)
        .SetVerticalAlignment(VerticalAlignment.MIDDLE)
        .SetMaxHeight(middleHeight)
        .SetBackgroundColor(PDFHelper.ColorRHBG1)
        .SetMarginTop(5)
        .SetMarginBottom(5)
        .SetBorder(Border.NO_BORDER)
        .SetBorderBottom(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThick))
        .SetPadding(padding)
        .Add(_logoRH.SetMaxHeight(16.0F)));
      tableFooter.AddCell(new Cell()
        .SetTextAlignment(TextAlignment.CENTER)
        .SetVerticalAlignment(VerticalAlignment.MIDDLE)
        .SetMaxHeight(middleHeight)
        .SetBackgroundColor(PDFHelper.ColorRHBG1)
        .SetBorder(Border.NO_BORDER)
        .SetBorderBottom(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThick))
        .SetPadding(padding)
        .Add(new Paragraph(_footerWebsite)));
      tableFooter.AddCell(new Cell()
        .SetTextAlignment(TextAlignment.RIGHT)
        .SetVerticalAlignment(VerticalAlignment.MIDDLE)
        .SetMaxHeight(middleHeight)
        .SetBackgroundColor(PDFHelper.ColorRHBG1)
        .SetMarginTop(0)
        .SetMarginBottom(0)
        .SetBorder(Border.NO_BORDER)
        .SetBorderBottom(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThick))
        .SetPadding(padding)
        .Add(new Paragraph(_footerCopyright).SetFontSize(6.0F)));


      tableFooter.AddCell(new Cell()
        .SetTextAlignment(TextAlignment.LEFT)
        .SetBorder(Border.NO_BORDER)
        .SetPadding(padding)
        .SetFont(_pdfHelper.GetFont(RHFont.Bold))
        .Add(new Paragraph(string.Format("Ausdruck: {0}", _creationDateTime.ToString()))));

      tableFooter.AddCell(new Cell()
        .SetTextAlignment(TextAlignment.CENTER)
        .SetBorder(Border.NO_BORDER)
        .SetPadding(padding)
        .SetFont(_pdfHelper.GetFont(RHFont.Bold))
        .Add(new Paragraph("")));

      tableFooter.AddCell(new Cell()
        .SetTextAlignment(TextAlignment.RIGHT)
        .SetBorder(Border.NO_BORDER)
        .SetPadding(padding)
        .SetFont(_pdfHelper.GetFont(RHFont.Bold))
        .Add(new Paragraph(_race.TimingDevice.IsNullOrEmpty() ? "" : string.Format("Timing: {0}", _race.TimingDevice))));

      return tableFooter.SetTextAlignment(TextAlignment.CENTER)
                .SetVerticalAlignment(VerticalAlignment.MIDDLE)
                .SetFont(_pdfHelper.GetFont(RHFont.Normal)).SetFontSize(10);
    }
  }

  class PageXofY : IEventHandler
  {
    protected PdfFormXObject placeholder;
    protected float side = 20;
    protected float x = 300;
    protected float y = 25;
    protected float space = 4.5f;
    protected float descent = 3;

    public PageXofY(PdfDocument pdf)
    {
      placeholder = new PdfFormXObject(new Rectangle(0, 0, side, side));
    }

    public void HandleEvent(Event @event)
    {
      PdfDocumentEvent docEvent = (PdfDocumentEvent)@event;
      PdfDocument pdfDoc = docEvent.GetDocument();
      PdfPage page = docEvent.GetPage();

      int pageNumber = pdfDoc.GetPageNumber(page);
      Rectangle pageSize = page.GetPageSize();
      PdfCanvas pdfCanvas = new PdfCanvas(page.GetLastContentStream(), page.GetResources(), pdfDoc);
      Canvas canvas = new Canvas(pdfCanvas, pageSize);
      Paragraph p = new Paragraph()
          .Add(string.Format("{0}/", pageNumber));

      canvas.ShowTextAligned(p, x, y, TextAlignment.RIGHT);
      pdfCanvas.AddXObjectAt(placeholder, x + space, y - descent);
      pdfCanvas.Release();
    }

    public void WriteTotal(PdfDocument pdfDoc)
    {
      Canvas canvas = new Canvas(placeholder, pdfDoc);
      canvas.ShowTextAligned(pdfDoc.GetNumberOfPages().ToString(), 0, descent, TextAlignment.LEFT);
    }
  }



  /** Base class for generating reports specific to a race
   *  It does not have any page specific setups, yet.
   */
  public abstract class PDFBaseRaceReport : IPDFReport
  {
    protected Race _race;
    protected AppDataModel _dm;
    protected PdfDocument _pdfDocument;
    protected Document _document;
    protected Margins _pageMargins;
    protected bool _debugAreas = false;

    protected PDFHelper _pdfHelper;

    public PDFBaseRaceReport(Race race)
    {
      _race = race;
      _dm = race.GetDataModel();
      _pdfDocument = null;
      _document = null;
    }

    protected abstract string getReportName();


    public virtual string ProposeFilePath()
    {
      string path;

      path = System.IO.Path.Combine(
        _dm.GetDB().GetDBPathDirectory(),
        System.IO.Path.GetFileNameWithoutExtension(_dm.GetDB().GetDBFileName()) + " - " + getReportName() + " - " + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".pdf"
      );

      return path;
    }

    protected abstract Margins getMargins();
    protected abstract void GenerateImpl(PdfDocument pdf, Document document, DateTime? creationDateTime = null);

    public virtual void Generate(Stream stream, DateTime? creationDateTime = null)
    {
      var writer = new PdfWriter(stream);
      _pdfHelper = new PDFHelper(_dm);
      _pdfDocument = new PdfDocument(writer);
      _pdfDocument.GetDocumentInfo().SetAuthor("Race Horology").SetTitle(getReportName());
      _document = new Document(_pdfDocument, PageSize.A4);

      _pageMargins = getMargins();

      GenerateImpl(_pdfDocument, _document, creationDateTime);

      _document.Close();
      _document = null;
      _pdfDocument = null;
    }
  }


  /** Base class for generating reports specific to a race
   *  It is intended for reports with a header / footer and has a margin set
   */
  public abstract class PDFRaceReport : PDFBaseRaceReport
  {
    PointsConverter _pointsConverter;

    public PDFRaceReport(Race race)
      : base(race)
    {
      _pointsConverter = new PointsConverter();
      OneGroupPerPage = false;
    }

    public bool OneGroupPerPage { get; set; }

    protected abstract string getTitle();
    protected abstract void addContent(PdfDocument pdf, Document document);

    protected override Margins getMargins() { return new Margins { Top = 24.0F, Bottom = 24.0F, Left = 24.0F, Right = 24.0F }; }


    protected override void GenerateImpl(PdfDocument pdf, Document document, DateTime? creationDateTime = null)
    {
      determineTableFontAndSize();

      var header = createHeader();
      var footer = createFooter(creationDateTime != null ? (DateTime)creationDateTime : DateTime.Now);

      pdf.AddEventHandler(PdfDocumentEvent.END_PAGE, header);
      pdf.AddEventHandler(PdfDocumentEvent.END_PAGE, footer);
      //var pageXofY = new PageXofY(pdf);
      //pdf.AddEventHandler(PdfDocumentEvent.END_PAGE, pageXofY);

      var mTop = header.Height + _pageMargins.Top;
      var mBottom = _pageMargins.Bottom + footer.Height;
      document.SetMargins(mTop, _pageMargins.Right, mBottom, _pageMargins.Left);

      addContent(pdf, document);

      //pageXofY.WriteTotal(pdf);
    }

    protected virtual ReportHeader createHeader()
    {
      return new ReportHeader(_pdfDocument, _document, _pdfHelper, _race, getTitle(), _pageMargins);
    }
    protected virtual ReportFooter createFooter(DateTime creationDateTime)
    {
      return new ReportFooter(_pdfDocument, _document, _pdfHelper, _race, getTitle(), _pageMargins, creationDateTime);
    }


    #region Font Specifics

    protected PdfFont _tableFont;
    protected PdfFont _tableFontHeader;
    protected PdfFont _tableFontOblique;
    protected float _tableFontSize;
    protected float _tableFontSizeHeader;

    protected virtual void determineTableFontAndSize()
    {
      _tableFont = _pdfHelper.GetFont(RHFont.Normal);
      _tableFontHeader = _pdfHelper.GetFont(RHFont.Bold);
      _tableFontOblique = _pdfHelper.GetFont(RHFont.Oblique);
      _tableFontSize = 9;
      _tableFontSizeHeader = _tableFontSize + 1;
    }

    #endregion

    protected Paragraph createCellParagraphForTable(string text, RHFont rhFont = RHFont.Normal)
    {
      if (text == null)
        text = string.Empty;

      var font = _tableFont;
      switch (rhFont)
      {
        case RHFont.Bold: font = _tableFontHeader; break;
        case RHFont.Oblique: font = _tableFontOblique; break;
      }
      return new Paragraph(text)
        .SetFont(font)
        .SetFontSize(_tableFontSize)
        .SetPaddingTop(0)
        .SetPaddingBottom(0)
        .SetPaddingLeft(0)
        .SetPaddingRight(0);
    }

    protected Paragraph createHeaderCellParagraphForTable(string text)
    {
      if (text == null)
        text = string.Empty;

      return new Paragraph(text)
        .SetFont(_tableFontHeader)
        .SetFontSize(_tableFontSizeHeader);
    }


    protected Cell createCellForTable(TextAlignment? textAlignment = TextAlignment.LEFT)
    {
      return new Cell()
        .SetBorder(Border.NO_BORDER)
        .SetPaddingTop(0)
        .SetPaddingBottom(0)
        .SetPaddingLeft(4)
        .SetPaddingRight(4)
        .SetTextAlignment(textAlignment);
    }

    protected Cell createCellForTable(int colspan, TextAlignment? textAlignment = TextAlignment.LEFT)
    {
      return new Cell(1, colspan)
        .SetBorder(Border.NO_BORDER)
        .SetPaddingTop(0)
        .SetPaddingBottom(0)
        .SetPaddingLeft(4)
        .SetPaddingRight(4)
        .SetTextAlignment(textAlignment);
    }

    protected string formatPoints(double points)
    {
      return (string)_pointsConverter.Convert(points, typeof(string), null, null);
    }

    protected string formatStartNumber(uint startNumber)
    {
      if (startNumber < 1)
        return "---";

      return startNumber.ToString();
    }
  }

  public abstract class PDFReport : PDFRaceReport
  {
    protected PositionConverter _positionConverter = new PositionConverter();

    protected int _nOptFields;

    public bool WithDiagram { get; set; } = true;
    public bool WithRaceHeader { get; set; } = true;
    // null preserves the historical live-list behavior for callers outside Berichte und Drucken.
    // An empty string explicitly means an ungrouped print list.
    public string Grouping { get; set; }

    protected ICollectionView groupedStartView(StartListViewProvider provider)
    {
      if (Grouping == null || Grouping == (provider.ActiveGrouping ?? "")) return provider.GetView();
      var entries = provider.GetView().Cast<StartListEntry>().ToList();
      // Keep the actual start sequence within every printed group, including reversed starts.
      if (!string.IsNullOrEmpty(Grouping))
        entries = entries.OrderBy(e => e, Comparer<StartListEntry>.Create((a, b) =>
          ParticipantGroupComparer.Compare(Grouping, a.Participant, b.Participant))).ToList();
      return makePrintView(entries);
    }

    protected ICollectionView groupedRunView(RaceRunResultViewProvider provider)
    {
      if (Grouping == null || Grouping == (provider.ActiveGrouping ?? "")) return provider.GetView();
      var entries = provider.GetView().Cast<RunResultWithPosition>().Select(r =>
      {
        // Preserve the effective official time, including any applied penalty time.
        var copy = new RunResultWithPosition(r.Participant);
        copy.SetRunTime(r.Runtime);
        copy.ResultCode = r.ResultCode;
        copy.DisqualText = r.DisqualText;
        return copy;
      }).ToList();
      var comparer = new RuntimeSorter();
      comparer.SetGrouping(Grouping);
      entries.Sort(comparer);
      ViewProviderHelpers.updatePositions(entries, Grouping, r => { });
      return makePrintView(entries);
    }

    protected ICollectionView groupedRaceView(RaceResultViewProvider provider)
      => CreateGroupedRaceView(provider, Grouping);

    internal static ICollectionView CreateGroupedRaceView(RaceResultViewProvider provider, string grouping)
    {
      if (grouping == null || grouping == (provider.ActiveGrouping ?? "")) return provider.GetView();
      var entries = provider.GetView().Cast<RaceResultItem>().Select(r =>
      {
        var copy = new RaceResultItem(r.Participant) { TotalTime = r.TotalTime, ResultCode = r.ResultCode,
          DisqualText = r.DisqualText, Points = r.Points };
        foreach (var sub in r.SubResults)
        {
          if (sub.Value == null) continue;
          var result = new RunResultWithPosition(r.Participant);
          result.SetRunTime(sub.Value.Runtime);
          result.ResultCode = sub.Value.RunResultCode;
          result.Position = sub.Value.Position;
          result.DiffToFirst = sub.Value.DiffToFirst;
          result.DiffToFirstPercentage = sub.Value.DiffToFirstPercentage;
          copy.SetRunResult(sub.Key, result);
        }
        return copy;
      }).ToList();
      var comparer = new TotalTimeSorter();
      comparer.SetGrouping(grouping);
      entries.Sort(comparer);
      ViewProviderHelpers.updatePositions(entries, grouping, r => { });
      return makePrintView(entries, grouping);
    }

    private ICollectionView makePrintView<T>(List<T> entries) => makePrintView(entries, Grouping);

    private static ICollectionView makePrintView<T>(List<T> entries, string grouping)
    {
      var view = new System.Windows.Data.ListCollectionView(entries);
      if (!string.IsNullOrEmpty(grouping))
        view.GroupDescriptions.Add(new System.Windows.Data.PropertyGroupDescription(grouping));
      return view;
    }

    public PDFReport(Race race) : base(race)
    {

      _nOptFields = 0;
    }

    protected abstract ICollectionView getView();
    protected abstract float[] getTableColumnsWidths();
    protected abstract void addHeaderToTable(Table table);
    protected abstract void addLineToTable(Table table, string group);
    protected abstract void addCommentLineToTable(Table table, string comment);
    protected abstract bool addLineToTable(Table table, object data, int i = 0);

    protected override void addContent(PdfDocument pdf, Document document)
    {
      if (WithRaceHeader)
      {
        Table raceProperties = getRacePropertyTable();
        if (raceProperties != null)
          document.Add(raceProperties);
      }


      var breaks = new List<int>();
      Table table = getResultsTable(breaks);

      TableRenderer tableRenderer = null;
      if (OneGroupPerPage) tableRenderer = new ForceSplitTableAtSpecificRowRenderer(table, breaks);
      //else tableRenderer = new SplitTableAtSpecificRowRenderer(table, breaks);

      if (tableRenderer != null)
        table.SetNextRenderer(tableRenderer);

      document.Add(table);
    }


    protected Table getRacePropertyTable()
    {
      var fontNormal = _pdfHelper.GetFont(RHFont.Normal);
      var fontBold = _pdfHelper.GetFont(RHFont.Bold);

      int paddingTopDefault = 0;
      int paddingTopSpace = 4;

      Cell createCell(int rs = 1, int cs = 1)
      {
        return new Cell(rs, cs)
          .SetPaddingTop(0)
          .SetPaddingBottom(0)
          .SetPaddingLeft(4)
          .SetPaddingRight(4)
          .SetVerticalAlignment(VerticalAlignment.BOTTOM)
          .SetBorder(Border.NO_BORDER);
      }

      string stringOrEmpty(string s)
      {
        if (string.IsNullOrEmpty(s))
          return "";
        return s;
      }

      var table = new Table(new float[] { 1, 1, 1, 1, 1 })
        .SetFontSize(10)
        .SetFont(fontNormal);

      table.SetWidth(UnitValue.CreatePercentValue(100));
      table.SetBorder(Border.NO_BORDER);

      if (_debugAreas)
        table.SetBorder(new SolidBorder(ColorConstants.RED, 1));

      table.AddCell(createCell()
        .Add(new Paragraph("Organisator:")
          .SetPaddingTop(paddingTopDefault)
          .SetFont(fontBold)));

      table.AddCell(createCell(1, 4)
        .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.Organizer))
          .SetPaddingTop(paddingTopDefault)
          .SetFont(fontBold)));

      table.AddCell(createCell(1, 3)
        .Add(new Paragraph("KAMPFGERICHT / JURY")
          .SetPaddingTop(paddingTopDefault)
          .SetFont(fontBold)));

      table.AddCell(createCell(1, 2)
        .Add(new Paragraph("TECHNISCHE DATEN")
          .SetPaddingTop(paddingTopDefault)
          .SetFont(fontBold)));

      table.AddCell(createCell()
        .Add(new Paragraph("Schiedsrichter:")
          .SetPaddingTop(paddingTopDefault)
          .SetFont(fontBold)));
      table.AddCell(createCell()
        .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.RaceReferee.Name))
          .SetPaddingTop(paddingTopDefault)));
      table.AddCell(createCell()
        .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.RaceReferee.Club))
          .SetPaddingTop(paddingTopDefault)));
      table.AddCell(createCell()
        .Add(new Paragraph("Streckenname:")
          .SetPaddingTop(paddingTopDefault)
          .SetFont(fontBold)));
      table.AddCell(createCell()
        .SetTextAlignment(TextAlignment.RIGHT)
        .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.CoarseName))
          .SetPaddingTop(paddingTopDefault)));

      table.AddCell(createCell()
        .Add(new Paragraph("Rennleiter:")
          .SetFont(fontBold)));
      table.AddCell(createCell()
        .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.RaceManager.Name))));
      table.AddCell(createCell()
        .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.RaceManager.Club))));

      bool displayHeights = _race.AdditionalProperties.StartHeight > 0 && _race.AdditionalProperties.FinishHeight > 0;
      table.AddCell(createCell()
        .Add(new Paragraph(displayHeights ? "Höhen (Start/Ziel/Diff):" : "")
          .SetFont(fontBold)));
      table.AddCell(createCell()
        .SetTextAlignment(TextAlignment.RIGHT)
        .Add(new Paragraph(
          displayHeights ?
            String.Format("{0} m / {1} m / {2} m", _race.AdditionalProperties.StartHeight, _race.AdditionalProperties.FinishHeight, _race.AdditionalProperties.StartHeight - _race.AdditionalProperties.FinishHeight) :
            "")));

      table.AddCell(createCell()
        .Add(new Paragraph("Trainervertreter:")
          .SetFont(fontBold)));
      table.AddCell(createCell()
        .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.TrainerRepresentative.Name))));
      table.AddCell(createCell()
        .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.TrainerRepresentative.Club))));
      table.AddCell(createCell()
        .Add(new Paragraph(_race.AdditionalProperties.CoarseLength > 0 ? "Streckenlänge:" : "")
          .SetFont(fontBold)));
      table.AddCell(createCell()
        .SetTextAlignment(TextAlignment.RIGHT)
        .Add(new Paragraph(_race.AdditionalProperties.CoarseLength > 0 ? string.Format("{0} m", _race.AdditionalProperties.CoarseLength) : "")));

      table.AddCell(createCell()
        .Add(new Paragraph("Auswertung / Zeitnahme:")
          .SetFont(fontBold)));
      table.AddCell(createCell()
        .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.Analyzer.Name))));
      table.AddCell(createCell()
        .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.Analyzer.Club))));
      if (string.IsNullOrEmpty(_race.AdditionalProperties.CoarseHomologNo))
      {
        table.AddCell(createCell(1, 2));
      }
      else
      {
        table.AddCell(createCell()
          .Add(new Paragraph("Homolog Nr.:")
            .SetFont(fontBold)));
        table.AddCell(createCell()
          .SetTextAlignment(TextAlignment.RIGHT)
          .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.CoarseHomologNo))));
      }

      table.AddCell(createCell(1, 1));
      table.AddCell(createCell(1, 2)
        .Add(new Paragraph("1. Durchgang")
          .SetPaddingTop(paddingTopSpace)
          .SetFont(fontBold)));
      table.AddCell(createCell(1, 2)
        .Add(new Paragraph("2. Durchgang")
          .SetPaddingTop(paddingTopSpace)
          .SetFont(fontBold)));

      table.AddCell(createCell()
        .Add(new Paragraph("Kurssetzer:")
          .SetPaddingTop(paddingTopDefault)
          .SetFont(fontBold)));
      table.AddCell(createCell()
        .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.RaceRun1.CoarseSetter.Name))));
      table.AddCell(createCell()
        .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.RaceRun1.CoarseSetter.Club))));
      table.AddCell(createCell()
        .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.RaceRun2.CoarseSetter.Name))));
      table.AddCell(createCell()
        .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.RaceRun2.CoarseSetter.Club))));

      table.AddCell(createCell()
        .Add(new Paragraph("Tore / R.-Änder.:")
          .SetPaddingTop(paddingTopDefault)
          .SetFont(fontBold)));
      table.AddCell(createCell(1, 2)
        .Add(new Paragraph(
          _race.AdditionalProperties.RaceRun1.Gates > 0 && _race.AdditionalProperties.RaceRun1.Turns > 0
          ? string.Format("{0} / {1}", _race.AdditionalProperties.RaceRun1.Gates, _race.AdditionalProperties.RaceRun1.Turns)
          : "")));
      table.AddCell(createCell(1, 2)
        .Add(new Paragraph(
          _race.AdditionalProperties.RaceRun2.Gates > 0 && _race.AdditionalProperties.RaceRun2.Turns > 0
          ? string.Format("{0} / {1}", _race.AdditionalProperties.RaceRun2.Gates, _race.AdditionalProperties.RaceRun2.Turns)
          : "")));

      table.AddCell(createCell()
        .Add(new Paragraph("Vorläufer:")
          .SetPaddingTop(paddingTopDefault)
          .SetFont(fontBold)));
      table.AddCell(createCell()
        .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.RaceRun1.Forerunner1.Name))));
      table.AddCell(createCell()
        .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.RaceRun1.Forerunner1.Club))));
      table.AddCell(createCell()
        .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.RaceRun2.Forerunner1.Name))));
      table.AddCell(createCell()
        .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.RaceRun2.Forerunner1.Club))));

      table.AddCell(createCell());
      table.AddCell(createCell()
        .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.RaceRun1.Forerunner2.Name))));
      table.AddCell(createCell()
        .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.RaceRun1.Forerunner2.Club))));
      table.AddCell(createCell()
        .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.RaceRun2.Forerunner2.Name))));
      table.AddCell(createCell()
        .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.RaceRun2.Forerunner2.Club))));

      table.AddCell(createCell());
      table.AddCell(createCell()
        .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.RaceRun1.Forerunner3.Name))));
      table.AddCell(createCell()
        .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.RaceRun1.Forerunner3.Club))));
      table.AddCell(createCell()
        .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.RaceRun2.Forerunner3.Name))));
      table.AddCell(createCell()
        .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.RaceRun2.Forerunner3.Club))));

      table.AddCell(createCell()
        .Add(new Paragraph("Startzeit:")
          .SetPaddingTop(paddingTopDefault)
          .SetFont(fontBold)));
      table.AddCell(createCell(1, 2)
        .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.RaceRun1.StartTime))));
      table.AddCell(createCell(1, 2)
        .Add(new Paragraph(stringOrEmpty(_race.AdditionalProperties.RaceRun2.StartTime))));


      string formatWeatherHeading()
      {
        if (string.IsNullOrEmpty(_race.AdditionalProperties.Snow))
          return "Wetter:";

        return "Wetter / Schnee:";
      }

      string formatWeather()
      {
        if (string.IsNullOrEmpty(_race.AdditionalProperties.Weather) && string.IsNullOrEmpty(_race.AdditionalProperties.Snow))
          return "";
        if (string.IsNullOrEmpty(_race.AdditionalProperties.Weather))
          return _race.AdditionalProperties.Snow;
        if (string.IsNullOrEmpty(_race.AdditionalProperties.Snow))
          return _race.AdditionalProperties.Weather;

        return string.Format("{0} / {1}", _race.AdditionalProperties.Weather, _race.AdditionalProperties.Snow);
      }

      table.AddCell(createCell()
        .Add(new Paragraph(formatWeatherHeading())
          .SetPaddingTop(paddingTopDefault)
          .SetFont(fontBold)));
      table.AddCell(createCell(1, 2)
        .Add(new Paragraph(formatWeather())));
      table.AddCell(createCell()
        .Add(new Paragraph("Temperatur (Start/Ziel):")
          .SetPaddingTop(paddingTopDefault)
          .SetFont(fontBold)));
      table.AddCell(createCell()
        .Add(new Paragraph(string.Format("{0} °C / {1} °C", _race.AdditionalProperties.TempStart, _race.AdditionalProperties.TempFinish))));

      table.AddCell(createCell(1, 5)
        .SetPaddingTop(2));
      table.AddCell(createCell(1, 5)
        .SetPaddingTop(2));

      return table;
    }


    protected virtual void calcNumOptFields(string[] excludeFields = null)
    {
      bool countFiled(string field)
      {
        return _race.IsFieldActive(field) && !(excludeFields != null && excludeFields.Contains(field));
      }

      _nOptFields = 0;
      if (countFiled("Code"))
        _nOptFields++;
      if (countFiled("Year"))
        _nOptFields++;
      if (countFiled("Nation"))
        _nOptFields++;
      if (countFiled("Club"))
        _nOptFields++;
      if (countFiled("Points"))
        _nOptFields++;
      if (countFiled("Percentage"))
        _nOptFields++;
    }

    protected override void determineTableFontAndSize()
    {
      _tableFont = _pdfHelper.GetFont(RHFont.Normal);
      _tableFontHeader = _pdfHelper.GetFont(RHFont.Bold);
      _tableFontOblique = _pdfHelper.GetFont(RHFont.Oblique);

      _tableFontSize = 9;
      if (_nOptFields > 3)
        _tableFontSize = 8;
      if (_nOptFields > 4)
        _tableFontSize = 7;

      _tableFontSizeHeader = _tableFontSize + 1;
    }

    protected virtual Table getResultsTable(List<int> breaks)
    {
      calcNumOptFields(); // Ensures the member _nOptFields is correct (used by getTableColumnsWidths())
      determineTableFontAndSize();

      var table = new Table(getTableColumnsWidths());

      table.SetWidth(UnitValue.CreatePercentValue(100));
      table.SetBorder(Border.NO_BORDER);
      table.SetPaddingBottom(0).SetMarginBottom(0);

      if (_debugAreas)
        table.SetBorder(new SolidBorder(ColorConstants.RED, 1));

      addHeaderToTable(table);

      var results = getView();
      var lr = results as System.Windows.Data.ListCollectionView;
      var row = -1;
      if (results?.Groups != null)
      {
        foreach (var group in results.Groups)
        {
          System.Windows.Data.CollectionViewGroup cvGroup = group as System.Windows.Data.CollectionViewGroup;
          addLineToTable(table, cvGroup.GetName());
          row++;

          int i = 0;
          foreach (var result in cvGroup.Items)
            if (addLineToTable(table, result, i))
            {
              i++;
              row++;
            }

          if (i == 0)
          {
            addCommentLineToTable(table, "keine Teilnehmer");
            row++;
          }
          breaks.Add(row);
        }
      }
      else if (results != null)
      {
        int i = 0;
        foreach (var result in results.SourceCollection)
          if (addLineToTable(table, result, i))
          {
            i++;
            row++;
          }
        breaks.Add(row);
      }

      return table;
    }
  }

  public class StartListReport : PDFReport
  {
    RaceRun _raceRun;

    public StartListReport(RaceRun rr) : base(rr.GetRace())
    {
      _raceRun = rr;
    }

    protected override void calcNumOptFields(string[] excludeFields = null)
    {
      base.calcNumOptFields(new[] { "Percentage" });
    }

    protected override string getReportName()
    {
      return string.Format("Startliste {0}. Durchgang", _raceRun.Run);
    }


    protected override string getTitle()
    {
      return string.Format("STARTLISTE {0}. Durchgang", _raceRun.Run);
    }


    protected override ICollectionView getView()
    {
      return groupedStartView(_raceRun.GetStartListProvider());
    }


    protected override float[] getTableColumnsWidths()
    {
      float[] columns = new float[3 + _nOptFields];
      for (int i = 0; i < columns.Length; i++)
        columns[i] = 1;

      return columns;
    }

    protected override void addHeaderToTable(Table table)
    {
      table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
        .ConfigureHeaderCell()
        .Add(createHeaderCellParagraphForTable("Stnr")));
      if (_race.IsFieldActive("Code"))
        table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
          .ConfigureHeaderCell()
          .Add(createHeaderCellParagraphForTable("Code")));
      table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
        .ConfigureHeaderCell()
        .Add(createHeaderCellParagraphForTable("Teilnehmer")));
      if (_race.IsFieldActive("Year"))
        table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
          .ConfigureHeaderCell()
          .Add(createHeaderCellParagraphForTable("JG")));
      if (_race.IsFieldActive("Nation"))
        table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
          .ConfigureHeaderCell()
          .Add(createHeaderCellParagraphForTable("VB")));
      if (_race.IsFieldActive("Club"))
        table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
          .ConfigureHeaderCell()
          .Add(createHeaderCellParagraphForTable("Verein")));
      if (_race.IsFieldActive("Points"))
        table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
          .ConfigureHeaderCell()
          .Add(createHeaderCellParagraphForTable("Punkte")));
      table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
        .ConfigureHeaderCell()
        .Add(createHeaderCellParagraphForTable("Laufzeit")));
    }


    protected override void addLineToTable(Table table, string group)
    {
      table.AddCell(new Cell(1, 1)
        .SetBorder(Border.NO_BORDER)
        .SetBorderTop(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThick))
        .SetBorderBottom(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThick))
        //.SetBackgroundColor(PDFHelper.ColorRHBG2)
        );

      table.AddCell(new Cell(1, 2 + _nOptFields)
        .SetBorder(Border.NO_BORDER)
        .SetBorderTop(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThick))
        .SetBorderBottom(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThick))
        //.SetBackgroundColor(PDFHelper.ColorRHBG2)
        .Add(new Paragraph(group)
          .SetPaddingTop(6)
          .SetFont(_pdfHelper.GetFont(RHFont.Bold)).SetFontSize(10)));
    }

    protected override void addCommentLineToTable(Table table, string comment)
    {
      table.AddCell(new Cell(1, 1)
        .SetBorder(Border.NO_BORDER)
        );

      table.AddCell(new Cell(1, 2 + _nOptFields)
        .SetBorder(Border.NO_BORDER)
        .Add(new Paragraph(comment)
          .SetFont(_pdfHelper.GetFont(RHFont.Oblique)).SetFontSize(10)));
    }



    protected override bool addLineToTable(Table table, object data, int i = 0)
    {
      StartListEntry rrwp = data as StartListEntry;
      if (rrwp == null)
        return false;

      Color bgColor = ColorConstants.WHITE;// new DeviceRgb(0.97f, 0.97f, 0.97f);
      if (i % 2 == 1)
        bgColor = PDFHelper.ColorRHBG1;

      // Startnumber
      table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).Add(createCellParagraphForTable(formatStartNumber(rrwp.StartNumber))));
      // Code
      if (_race.IsFieldActive("Code"))
        table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(rrwp.Participant.Participant.CodeOrSvId)));
      // Name
      table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(rrwp.Participant.Participant.Fullname)));
      // Year
      if (_race.IsFieldActive("Year"))
        table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(string.Format("{0}", rrwp.Year))));
      // VB
      if (_race.IsFieldActive("Nation"))
        table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(rrwp.Participant.Participant.Nation)));
      // Club
      if (_race.IsFieldActive("Club"))
        table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(rrwp.Club)));
      // Points
      if (_race.IsFieldActive("Points"))
        table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).Add(createCellParagraphForTable(formatPoints(rrwp.Points))));
      // Runtime
      table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).SetBorderBottom(new DottedBorder(1F)));

      return true;
    }
  }

  public class StartListReport2ndRun : PDFReport
  {
    RaceRun _raceRun;

    ResultTimeAndCodeConverter _timeConverter = new ResultTimeAndCodeConverter();

    public StartListReport2ndRun(RaceRun rr) : base(rr.GetRace())
    {
      _raceRun = rr;
    }

    protected override void calcNumOptFields(string[] excludeFields = null)
    {
      base.calcNumOptFields(new[] { "Percentage" });
    }

    protected override string getReportName()
    {
      return string.Format("Startliste {0}. Durchgang", _raceRun.Run);
    }


    protected override string getTitle()
    {
      return string.Format("STARTLISTE {0}. Durchgang", _raceRun.Run);
    }


    protected override ICollectionView getView()
    {
      return groupedStartView(_raceRun.GetStartListProvider());
    }


    protected override float[] getTableColumnsWidths()
    {
      float[] columns = new float[5 + _nOptFields];
      for (int i = 0; i < columns.Length; i++)
        columns[i] = 1;

      return columns;
    }

    protected override void addHeaderToTable(Table table)
    {
      table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
        .ConfigureHeaderCell()
        .Add(createHeaderCellParagraphForTable("Lfnr")));
      table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
        .ConfigureHeaderCell()
        .Add(createHeaderCellParagraphForTable("Stnr")));
      if (_race.IsFieldActive("Code"))
        table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
          .ConfigureHeaderCell()
          .Add(createHeaderCellParagraphForTable("Code")));
      table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
        .ConfigureHeaderCell()
        .Add(createHeaderCellParagraphForTable("Teilnehmer")));
      if (_race.IsFieldActive("Year"))
        table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
          .ConfigureHeaderCell()
          .Add(createHeaderCellParagraphForTable("JG")));
      if (_race.IsFieldActive("Nation"))
        table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
          .ConfigureHeaderCell()
          .Add(createHeaderCellParagraphForTable("VB")));
      if (_race.IsFieldActive("Club"))
        table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
          .ConfigureHeaderCell()
          .Add(createHeaderCellParagraphForTable("Verein")));
      if (_race.IsFieldActive("Points"))
        table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
          .ConfigureHeaderCell()
          .Add(createHeaderCellParagraphForTable("Punkte")));
      table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
        .ConfigureHeaderCell()
        .Add(createHeaderCellParagraphForTable(getPreviousTimeHeader())));
      table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
        .ConfigureHeaderCell()
        .Add(createHeaderCellParagraphForTable("Laufzeit")));
    }


    /// <summary>
    /// Header of the column with the time the start order is based on: time of previous run, sum or best of all previous runs
    /// </summary>
    string getPreviousTimeHeader()
    {
      uint previousRun = _raceRun.Run - 1;
      if (previousRun > 1)
      {
        switch ((_raceRun.GetStartListProvider() as BasedOnResultsFirstRunStartListViewProvider)?.BasedOn)
        {
          case BasedOnResultsFirstRunStartListViewProvider.EBasedOn.SumOfPreviousRuns:
            return string.Format("Summe 1-{0}", previousRun);
          case BasedOnResultsFirstRunStartListViewProvider.EBasedOn.BestOfPreviousRuns:
            return string.Format("Beste 1-{0}", previousRun);
        }
      }

      return string.Format("Zeit-{0}", previousRun);
    }


    protected override void addLineToTable(Table table, string group)
    {
      table.AddCell(new Cell(1, 2)
        .SetBorder(Border.NO_BORDER)
        .SetBorderTop(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThick))
        .SetBorderBottom(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThick))
        //.SetBackgroundColor(PDFHelper.ColorRHBG2)
        );

      table.AddCell(new Cell(1, 3 + _nOptFields)
        .SetBorder(Border.NO_BORDER)
        .SetBorderTop(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThick))
        .SetBorderBottom(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThick))
        //.SetBackgroundColor(PDFHelper.ColorRHBG2)
        .Add(new Paragraph(group)
          .SetPaddingTop(6)
          .SetFont(_pdfHelper.GetFont(RHFont.Bold)).SetFontSize(10)));
    }

    protected override void addCommentLineToTable(Table table, string comment)
    {
      table.AddCell(new Cell(1, 2)
        .SetBorder(Border.NO_BORDER)
        );

      table.AddCell(new Cell(1, 3 + _nOptFields)
        .SetBorder(Border.NO_BORDER)
        .Add(new Paragraph(comment)
          .SetFont(_pdfHelper.GetFont(RHFont.Oblique)).SetFontSize(10)));
    }


    protected override bool addLineToTable(Table table, object data, int i = 0)
    {
      StartListEntry sle = data as StartListEntry;
      StartListEntryAdditionalRun sler = data as StartListEntryAdditionalRun;
      if (sle == null)
        return false;

      Color bgColor = ColorConstants.WHITE;// new DeviceRgb(0.97f, 0.97f, 0.97f);
      if (i % 2 == 1)
        bgColor = PDFHelper.ColorRHBG1;

      // Running Number
      table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).Add(createCellParagraphForTable(string.Format("{0}", (i + 1)))));
      // Startnumber
      table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).Add(createCellParagraphForTable(formatStartNumber(sle.StartNumber))));
      // Code
      if (_race.IsFieldActive("Code"))
        table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(sle.Participant.Participant.CodeOrSvId)));
      // Name
      table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(sle.Participant.Participant.Fullname)));
      // Year
      if (_race.IsFieldActive("Year"))
        table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(string.Format("{0}", sle.Year))));
      // VB
      if (_race.IsFieldActive("Nation"))
        table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(sle.Participant.Participant.Nation)));
      // Club
      if (_race.IsFieldActive("Club"))
        table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(sle.Club)));
      // Points
      if (_race.IsFieldActive("Points"))
        table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).Add(createCellParagraphForTable(formatPoints(sle.Points))));

      // Runtime 1st run
      if (sler != null)
        table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).Add(createCellParagraphForTable(
          (string)_timeConverter.Convert(new object[] { sler.Runtime, sler.ResultCode }, typeof(string), null, null))));
      else
        table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).SetBorderBottom(new DottedBorder(1F)));

      // Empty runtime slot
      table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).SetBorderBottom(new DottedBorder(1F)));

      return true;
    }
  }


  /// <summary>
  /// Lists all participants of a race grouped by club, e.g. for handing out and taking back the start numbers
  /// </summary>
  public class ClubRegistrationReport : PDFReport
  {
    Dictionary<string, int> _participantsPerClub = new Dictionary<string, int>();

    public ClubRegistrationReport(Race race) : base(race)
    {
      WithRaceHeader = false;
      OneGroupPerPage = true;
    }

    protected override void calcNumOptFields(string[] excludeFields = null)
    {
      base.calcNumOptFields(new[] { "Club", "Percentage" });
    }

    protected override string getReportName()
    {
      return "Vereinsmeldungen";
    }


    protected override string getTitle()
    {
      return "VEREINSMELDUNGEN";
    }


    static string clubName(RaceParticipant rp)
    {
      return rp.Club?.Trim() ?? string.Empty;
    }

    protected override ICollectionView getView()
    {
      var culture = StringComparer.CurrentCultureIgnoreCase;

      // The groups appear in the order of their first item: clubs alphabetically, participants without club last,
      // within a club by start number, participants without start number last
      var participants = _race.GetParticipants()
        .OrderBy(rp => clubName(rp) == string.Empty)
        .ThenBy(rp => clubName(rp), culture)
        .ThenBy(rp => rp.StartNumber == 0)
        .ThenBy(rp => rp.StartNumber)
        .ThenBy(rp => rp.Name, culture)
        .ThenBy(rp => rp.Firstname, culture)
        .ToList();

      _participantsPerClub = participants
        .GroupBy(rp => clubName(rp))
        .ToDictionary(g => g.Key, g => g.Count());

      var view = new System.Windows.Data.ListCollectionView(participants);
      view.GroupDescriptions.Add(new System.Windows.Data.PropertyGroupDescription(null, new ClubNameConverter()));
      return view;
    }

    class ClubNameConverter : System.Windows.Data.IValueConverter
    {
      public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
      {
        return value is RaceParticipant rp ? clubName(rp) : string.Empty;
      }

      public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
      {
        throw new NotImplementedException();
      }
    }


    protected override float[] getTableColumnsWidths()
    {
      float[] columns = new float[5 + _nOptFields];
      for (int i = 0; i < columns.Length; i++)
        columns[i] = 1;

      return columns;
    }

    protected override void addHeaderToTable(Table table)
    {
      table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
        .ConfigureHeaderCell()
        .Add(createHeaderCellParagraphForTable("Stnr")));
      if (_race.IsFieldActive("Code"))
        table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
          .ConfigureHeaderCell()
          .Add(createHeaderCellParagraphForTable("Code")));
      table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
        .ConfigureHeaderCell()
        .Add(createHeaderCellParagraphForTable("Teilnehmer")));
      if (_race.IsFieldActive("Year"))
        table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
          .ConfigureHeaderCell()
          .Add(createHeaderCellParagraphForTable("JG")));
      if (_race.IsFieldActive("Nation"))
        table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
          .ConfigureHeaderCell()
          .Add(createHeaderCellParagraphForTable("VB")));
      table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
        .ConfigureHeaderCell()
        .Add(createHeaderCellParagraphForTable("Klasse")));
      if (_race.IsFieldActive("Points"))
        table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
          .ConfigureHeaderCell()
          .Add(createHeaderCellParagraphForTable("Punkte")));
      table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
        .ConfigureHeaderCell()
        .Add(createHeaderCellParagraphForTable("Ausgegeben")));
      table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
        .ConfigureHeaderCell()
        .Add(createHeaderCellParagraphForTable("Rücknahme")));
    }


    protected override void addLineToTable(Table table, string group)
    {
      _participantsPerClub.TryGetValue(group ?? string.Empty, out int nParticipants);
      string clubText = string.Format("{0} ({1} Teilnehmer)", string.IsNullOrEmpty(group) ? "ohne Verein" : group, nParticipants);

      table.AddCell(new Cell(1, 1)
        .SetBorder(Border.NO_BORDER)
        .SetBorderTop(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThick))
        .SetBorderBottom(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThick))
        );

      table.AddCell(new Cell(1, 4 + _nOptFields)
        .SetBorder(Border.NO_BORDER)
        .SetBorderTop(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThick))
        .SetBorderBottom(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThick))
        .Add(new Paragraph(clubText)
          .SetPaddingTop(6)
          .SetFont(_pdfHelper.GetFont(RHFont.Bold)).SetFontSize(10)));
    }

    protected override void addCommentLineToTable(Table table, string comment)
    {
      table.AddCell(new Cell(1, 1)
        .SetBorder(Border.NO_BORDER)
        );

      table.AddCell(new Cell(1, 4 + _nOptFields)
        .SetBorder(Border.NO_BORDER)
        .Add(new Paragraph(comment)
          .SetFont(_pdfHelper.GetFont(RHFont.Oblique)).SetFontSize(10)));
    }


    protected override bool addLineToTable(Table table, object data, int i = 0)
    {
      RaceParticipant rp = data as RaceParticipant;
      if (rp == null)
        return false;

      Color bgColor = ColorConstants.WHITE;
      if (i % 2 == 1)
        bgColor = PDFHelper.ColorRHBG1;

      // Startnumber
      table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).Add(createCellParagraphForTable(formatStartNumber(rp.StartNumber))));
      // Code
      if (_race.IsFieldActive("Code"))
        table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(rp.Participant.CodeOrSvId)));
      // Name
      table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(rp.Fullname)));
      // Year
      if (_race.IsFieldActive("Year"))
        table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(string.Format("{0}", rp.Year))));
      // VB
      if (_race.IsFieldActive("Nation"))
        table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(rp.Nation)));
      // Class
      table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(rp.Class?.Name)));
      // Points
      if (_race.IsFieldActive("Points"))
        table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).Add(createCellParagraphForTable(formatPoints(rp.Points))));
      // Empty slots to tick off the handed out and the returned start number, indented to be recognizable as separate fields
      for (int slot = 0; slot < 2; slot++)
        table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor)
          .Add(createCellParagraphForTable("\u00A0").SetMarginLeft(12).SetBorderBottom(new DottedBorder(1F))));

      return true;
    }
  }

  public class TimerReport : PDFReport
  {
    RaceRun _raceRun;

    public TimerReport(RaceRun rr) : base(rr.GetRace())
    {
      _raceRun = rr;
      WithRaceHeader = false;
    }

    protected override Table getResultsTable(List<int> breaks)
    {
      //calcNumOptFields(); // Ensures the member _nOptFields is correct (used by getTableColumnsWidths())
      //determineTableFontAndSize();

      float[] cols = { 0.1F, 0.0F, 0.1F, 0.1F, 0.0F, 0.1F, 0.1F, 0.0F, 0.1F, 0.1F, 0.0F, 0.1F, 0.1F, 0.0F, 0.1F, 0.1F, 0.0F, 0.1F };
      Table table = new Table(UnitValue.CreatePercentArray(cols));

      table.SetWidth(UnitValue.CreatePercentValue(100));
      table.SetBorder(Border.NO_BORDER);
      table.SetPaddingBottom(0).SetMarginBottom(0);

      if (_debugAreas)
        table.SetBorder(new SolidBorder(ColorConstants.RED, 1));

      addHeaderToTable(table);

      var results = getView();
      var lr = results as System.Windows.Data.ListCollectionView;
      if (results.Groups != null)
      {

        foreach (var group in results.Groups)
        {
          System.Windows.Data.CollectionViewGroup cvGroup = group as System.Windows.Data.CollectionViewGroup;
          addLineToTable(table, cvGroup.GetName());

          int k = 0;
          int i = 0;
          foreach (var result in cvGroup.Items)
          {
            if (addLineToTable(table, result, i))
            {
              i++; k++;
            }
            if (k == 6)
              k = 0;
          }
          if (k < 6)
            addEmptyCellsToTable(table, k);
          if (i == 0)
            addCommentLineToTable(table, "keine Teilnehmer");
        }
      }
      else
      {
        int i = 0;
        int k = 0;

        foreach (var result in results.SourceCollection)
        {
          if (addLineToTable(table, result, i))
            i++; k++;

          if (k == 6)
            k = 0;
        }
        if (k < 6)
          addEmptyCellsToTable(table, k);

      }

      return table;
    }

    protected void addEmptyCellsToTable(Table table, int k)
    {
      k = 6 - k;
      for (int i = 1; i <= k; i++)
      {
        table.AddCell(createCellForTable(TextAlignment.RIGHT).Add(createCellParagraphForTable("")));
        table.AddCell(createCellForTable(TextAlignment.RIGHT).Add(createCellParagraphForTable("")));
        table.AddCell(createCellForTable(TextAlignment.RIGHT).Add(createCellParagraphForTable("")));

      }
    }

    protected override void calcNumOptFields(string[] excludeFields = null)
    {
      base.calcNumOptFields(new[] { "Percentage" });
    }

    protected override string getReportName()
    {
      return string.Format("Zeitnehmer Checkliste {0}. Durchgang", _raceRun.Run);
    }


    protected override string getTitle()
    {
      return string.Format("Zeitnehmer Checkliste {0}. Durchgang", _raceRun.Run);
    }


    protected override ICollectionView getView()
    {
      return _raceRun.GetStartListProvider().GetView();
    }


    protected override float[] getTableColumnsWidths()
    {
      /*
       * float[] columns = new float[3 + _nOptFields];
      for (int i = 0; i < columns.Length; i++)
        columns[i] = 1;
        */
      float[] columns = new float[18];
      return columns;
    }

    protected override void addHeaderToTable(Table table)
    {
      //preserve function for later use, but do not add a header in this report!


    }


    protected override void addLineToTable(Table table, string group)
    {

      table.AddCell(new Cell(1, 1)
       .SetBorder(Border.NO_BORDER)
       //.SetBackgroundColor(PDFHelper.ColorRHBG2)
       );

      table.AddCell(new Cell(1, 17)
        .SetBorder(Border.NO_BORDER)
        //.SetBackgroundColor(PDFHelper.ColorRHBG2)
        .Add(new Paragraph(group)
          .SetPaddingTop(6)
          .SetFont(_pdfHelper.GetFont(RHFont.Bold)).SetFontSize(10)));

    }

    protected override void addCommentLineToTable(Table table, string comment)
    {


      table.AddCell(new Cell(1, 1)
         .SetBorder(Border.NO_BORDER)
         );

      table.AddCell(new Cell(1, 17)
        .SetBorder(Border.NO_BORDER)
        .Add(new Paragraph(comment)
          .SetFont(_pdfHelper.GetFont(RHFont.Oblique)).SetFontSize(10)));

    }



    protected override bool addLineToTable(Table table, object data, int i = 0)
    {
      StartListEntry rrwp = data as StartListEntry;
      if (rrwp == null)
        return false;

      Color bgColor = ColorConstants.WHITE;// new DeviceRgb(0.97f, 0.97f, 0.97f);
      if (i % 2 == 1)
        bgColor = PDFHelper.ColorRHBG1;

      table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor)
        .SetBorderLeft(new SolidBorder(0.5f))
        .SetBorderTop(new SolidBorder(0.5f))
        .SetBorderBottom(new SolidBorder(0.5f))
        .Add(createCellParagraphForTable("")));

      // Startnumber
      string StartNumber = (rrwp.StartNumber == 0 ? "       " : formatStartNumber(rrwp.StartNumber));
      table.AddCell(createCellForTable(TextAlignment.CENTER).SetBackgroundColor(bgColor)
      .SetBorderBottom(new DottedBorder(0.5f))
      .SetBorderTop(new DottedBorder(0.5f))
      .Add(createCellParagraphForTable(StartNumber).SetFont(_pdfHelper.GetFont(RHFont.Normal)).SetFontSize(10)));

      table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor)
        .SetBorderRight(new SolidBorder(0.5f))
        .SetBorderTop(new SolidBorder(0.5f))
        .SetBorderBottom(new SolidBorder(0.5f))
      .Add(createCellParagraphForTable("")));

      return true;
    }
  }

  public abstract class ResultReport : PDFReport
  {
    protected ResultTimeAndCodeConverter _timeConverter = new ResultTimeAndCodeConverter();

    protected ResultReport(Race race) : base(race)
    { }


    protected abstract void addLineToTable(Table table, RunResultWithPosition data, string notes, int i = 0);
    protected abstract void addSubHeaderToTable(Table table, string group);

    protected virtual Table addNotFinishedPart(Table table, RaceRun rr)
    {
      List<RunResultWithPosition> itemsToPrint = new List<RunResultWithPosition>();
      foreach (var obj in rr.GetResultViewProvider().GetView())
      {
        var rrwpPenalty = obj as PenaltyRunResultWithPosition;
        if (!(obj is RunResultWithPosition rrwp))
          continue;

        var resultCode = rrwpPenalty?.OrgResultCode ?? rrwp.ResultCode;
        if (resultCode != RunResult.EResultCode.NiZ)
          continue;

        itemsToPrint.Add(rrwp);
      }

      if (itemsToPrint.Count == 0)
        return table;

      addSubHeaderToTable(table, string.Format("Nicht im Ziel {0}. Durchgang", rr.Run));

      int i = 0;
      foreach (var item in itemsToPrint)
      {
        addLineToTable(table, item, "", i);
        //i++;
      }

      return table;
    }


    protected virtual Table addDisqualifiedTable(Table table, RaceRun rr)
    {
      List<RunResultWithPosition> itemsToPrint = new List<RunResultWithPosition>();
      foreach (var obj in rr.GetResultViewProvider().GetView())
      {
        var rrwpPenalty = obj as PenaltyRunResultWithPosition;
        if (!(obj is RunResultWithPosition rrwp))
          continue;

        var resultCode = rrwpPenalty?.OrgResultCode ?? rrwp.ResultCode;
        if (resultCode != RunResult.EResultCode.DIS)
          continue;

        itemsToPrint.Add(rrwp);
      }

      if (itemsToPrint.Count == 0)
        return table;

      addSubHeaderToTable(table, string.Format("Disqualifiziert im {0}. Durchgang", rr.Run));

      int i = 0;
      foreach (var item in itemsToPrint)
      {
        addLineToTable(table, item, item.DisqualText, i);
        //i++;
      }

      return table;
    }


    protected virtual Table addNotStartedTable(Table table, RaceRun rr)
    {
      List<RunResultWithPosition> itemsToPrint = new List<RunResultWithPosition>();
      foreach (var obj in rr.GetResultViewProvider().GetView())
      {
        if (!(obj is RunResultWithPosition item))
          continue;

        if (item.ResultCode != RunResult.EResultCode.NaS)
          continue;

        itemsToPrint.Add(item);
      }

      if (itemsToPrint.Count == 0)
        return table;

      addSubHeaderToTable(table, string.Format("Nicht am Start {0}. Durchgang", rr.Run));

      int i = 0;
      foreach (var item in itemsToPrint)
      {
        addLineToTable(table, item, "", i);
        //i++;
      }

      return table;
    }

    protected virtual Table addPenaltyTable(Table table, RaceRun rr)
    {
      if (rr.GetResultViewProvider() is PenaltyRaceRunResultViewProvider rvp)
      {
        List<PenaltyRunResultWithPosition> itemsToPrint = new List<PenaltyRunResultWithPosition>();
        foreach (var obj in rvp.GetView())
        {
          if (!(obj is PenaltyRunResultWithPosition item))
            continue;

          if (!item.PenaltyApplied)
            continue;

          itemsToPrint.Add(item);
        }

        if (itemsToPrint.Count == 0)
          return table;

        var heading = rvp.Mode == PenaltyRaceRunResultViewProvider.EMode.WorstPlusSeconds
          ? "Anwendung der Sollzeit im {0}. Durchgang"
          : "Anwendung der Penaltyzeit im {0}. Durchgang";
        addSubHeaderToTable(table, string.Format(heading, rr.Run));

        int i = 0;
        foreach (var item in itemsToPrint)
        {
          var text = string.Format("{0} → {1}",
            (string)_timeConverter.Convert(new object[] { item.OrgRuntime, item.OrgResultCode }, typeof(string), null, null),
            (string)_timeConverter.Convert(new object[] { item.Runtime, item.ResultCode }, typeof(string), null, null)
            );
          addLineToTable(table, item, text, i);
          //i++;
        }

      }
      return table;
    }

  }


  public class RaceRunResultReport : ResultReport
  {
    RaceRun _raceRun;
    PercentageConverter _percentageConverter = new PercentageConverter(false);


    public RaceRunResultReport(RaceRun rr) : base(rr.GetRace())
    {
      _raceRun = rr;
    }

    protected override string getReportName()
    {
      return string.Format("Ergebnis {0}. Durchgang", _raceRun.Run);
    }


    protected override string getTitle()
    {
      return string.Format("ERGEBNISLISTE {0}. Durchgang", _raceRun.Run);
    }


    protected override ICollectionView getView()
    {
      return groupedRunView((RaceRunResultViewProvider)_raceRun.GetResultViewProvider());
    }

    protected override float[] getTableColumnsWidths()
    {
      float[] columns = new float[5 + _nOptFields];
      for (int i = 0; i < columns.Length; i++)
        columns[i] = 1;

      return columns;
    }

    protected override void addHeaderToTable(Table table)
    {
      table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
        .ConfigureHeaderCell()
        .Add(createHeaderCellParagraphForTable("Rang")));
      table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
        .ConfigureHeaderCell()
        .Add(createHeaderCellParagraphForTable("Stnr")));
      if (_race.IsFieldActive("Code"))
        table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
          .ConfigureHeaderCell()
          .Add(createHeaderCellParagraphForTable("Code")));
      table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
        .ConfigureHeaderCell()
        .Add(createHeaderCellParagraphForTable("Teilnehmer")));
      if (_race.IsFieldActive("Year"))
        table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
          .ConfigureHeaderCell()
          .Add(createHeaderCellParagraphForTable("JG")));
      if (_race.IsFieldActive("Nation"))
        table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
          .ConfigureHeaderCell()
          .Add(createHeaderCellParagraphForTable("VB")));
      if (_race.IsFieldActive("Club"))
        table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
          .ConfigureHeaderCell()
          .Add(createHeaderCellParagraphForTable("Verein")));
      table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
        .ConfigureHeaderCell()
        .Add(createHeaderCellParagraphForTable("Laufzeit")));
      table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
        .ConfigureHeaderCell()
        .Add(createHeaderCellParagraphForTable("Diff [s]")));
      if (_race.IsFieldActive("Percentage"))
        table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
          .ConfigureHeaderCell()
          .Add(createHeaderCellParagraphForTable("Diff [%]")));
      if (_race.IsFieldActive("Points"))
        table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
          .ConfigureHeaderCell()
          .Add(createHeaderCellParagraphForTable("Punkte")));
    }


    protected override void addLineToTable(Table table, string group)
    {
      table.AddCell(new Cell(1, 2)
        .SetBorder(Border.NO_BORDER)
        .SetBorderTop(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThick))
        .SetBorderBottom(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThick))
        );

      table.AddCell(new Cell(1, 3 + _nOptFields)
        .SetBorder(Border.NO_BORDER)
        .SetBorderTop(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThick))
        .SetBorderBottom(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThick))
        .Add(new Paragraph(group)
          .SetPaddingTop(6)
          .SetFont(_pdfHelper.GetFont(RHFont.Bold)).SetFontSize(10)));
    }

    protected override void addCommentLineToTable(Table table, string comment)
    {
      table.AddCell(new Cell(1, 2)
        .SetBorder(Border.NO_BORDER)
        );

      table.AddCell(new Cell(1, 3 + _nOptFields)
        .SetBorder(Border.NO_BORDER)
        .Add(new Paragraph(comment)
          .SetFont(_pdfHelper.GetFont(RHFont.Oblique)).SetFontSize(10)));
    }

    protected override void addSubHeaderToTable(Table table, string group)
    {
      table.AddCell(new Cell(1, 2)
        .SetBorder(Border.NO_BORDER)
        );

      table.AddCell(new Cell(1, 3 + _nOptFields)
        .SetBorder(Border.NO_BORDER)
        .Add(new Paragraph(group)
          .SetPaddingTop(12)
          .SetFont(_pdfHelper.GetFont(RHFont.Bold)).SetFontSize(10)));
    }


    protected override bool addLineToTable(Table table, object data, int i = 0)
    {
      RunResultWithPosition rrwp = data as RunResultWithPosition;
      if (rrwp == null)
        return false;

      if (rrwp.ResultCode == RunResult.EResultCode.NotSet)
        return false;

      Color bgColor = ColorConstants.WHITE;// new DeviceRgb(0.97f, 0.97f, 0.97f);
      if (i % 2 == 1)
        bgColor = PDFHelper.ColorRHBG1;

      // Position
      table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).Add(createCellParagraphForTable((string)_positionConverter.Convert(rrwp.Position, typeof(string), null, null))));
      // Startnumber
      table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).Add(createCellParagraphForTable(formatStartNumber(rrwp.StartNumber))));
      // Code
      if (_race.IsFieldActive("Code"))
        table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).Add(createCellParagraphForTable(rrwp.Participant.Participant.CodeOrSvId)));
      // Name
      table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(rrwp.Participant.Participant.Fullname)));
      // Year
      if (_race.IsFieldActive("Year"))
        table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(string.Format("{0}", rrwp.Year))));
      // VB
      if (_race.IsFieldActive("Nation"))
        table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(rrwp.Participant.Participant.Nation)));
      // Club
      if (_race.IsFieldActive("Club"))
        table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(rrwp.Club)));

      // Runtime
      table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor)
        .Add(createCellParagraphForTable((string)_timeConverter.Convert(new object[] { rrwp.Runtime, rrwp.ResultCode }, typeof(string), null, null))));
      // Diff
      table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).Add(createCellParagraphForTable(string.Format("{0}", rrwp.DiffToFirst.ToRaceTimeString()))));
      if (_race.IsFieldActive("Percentage"))
        table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).Add(createCellParagraphForTable(
        (string)_percentageConverter.Convert(rrwp.DiffToFirstPercentage, typeof(string), null, null))));

      // Points
      if (_race.IsFieldActive("Points"))
        table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).Add(createCellParagraphForTable(formatPoints(-1.0/*TODO: rrwp.Points*/))));

      return true;
    }


    protected override void addLineToTable(Table table, RunResultWithPosition rrwp, string notes, int i = 0)
    {
      Color bgColor = ColorConstants.WHITE;// new DeviceRgb(0.97f, 0.97f, 0.97f);
      if (i % 2 == 1)
        bgColor = PDFHelper.ColorRHBG1;

      // Position
      table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).Add(createCellParagraphForTable("")));
      // Startnumber
      table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).Add(createCellParagraphForTable(formatStartNumber(rrwp.StartNumber))));
      // Code
      if (_race.IsFieldActive("Code"))
        table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).Add(createCellParagraphForTable(rrwp.Participant.Participant.CodeOrSvId)));
      // Name
      table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(rrwp.Participant.Participant.Fullname)));
      // Year
      if (_race.IsFieldActive("Year"))
        table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(string.Format("{0}", rrwp.Year))));
      // VB
      if (_race.IsFieldActive("Nation"))
        table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(rrwp.Participant.Participant.Nation)));
      // Club
      if (_race.IsFieldActive("Club"))
        table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(rrwp.Club)));

      int colSpan = 2;
      if (_race.IsFieldActive("Percentage"))
        colSpan++;
      if (_race.IsFieldActive("Points"))
        colSpan++;

      // Notes
      table.AddCell(createCellForTable(colSpan, TextAlignment.LEFT).SetBackgroundColor(bgColor).Add(createCellParagraphForTable(notes)));
    }


    protected override Table getResultsTable(List<int> breaks)
    {
      Table table = base.getResultsTable(breaks);

      addNotStartedTable(table, _raceRun);
      addNotFinishedPart(table, _raceRun);
      addDisqualifiedTable(table, _raceRun);
      addPenaltyTable(table, _raceRun);

      return table;
    }

  }

  public class RaceResultReport : ResultReport
  {
    PercentageConverter _percentageConverter = new PercentageConverter(false);

    public RaceResultReport(Race race) : base(race)
    {
    }


    protected override string getReportName()
    {
      return string.Format("Ergebnis Gesamt");
    }

    protected override string getTitle()
    {
      return string.Format("ERGEBNISLISTE");
    }


    protected override ICollectionView getView()
    {
      return groupedRaceView(_race.GetResultViewProvider());
    }


    protected override float[] getTableColumnsWidths()
    {
      float[] columns = new float[5 + _nOptFields + _race.GetMaxRun()];
      for (int i = 0; i < columns.Length; i++)
        columns[i] = 1F;

      return columns;
    }

    protected override void addHeaderToTable(Table table)
    {
      table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
        .ConfigureHeaderCell()
        .Add(createHeaderCellParagraphForTable("Rang")));
      table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
        .ConfigureHeaderCell()
        .Add(createHeaderCellParagraphForTable("Stnr")));
      if (_race.IsFieldActive("Code"))
        table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
          .ConfigureHeaderCell()
          .Add(createHeaderCellParagraphForTable("Code")));
      table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
        .ConfigureHeaderCell()
        .Add(createHeaderCellParagraphForTable("Teilnehmer")));
      if (_race.IsFieldActive("Year"))
        table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
          .ConfigureHeaderCell()
          .Add(createHeaderCellParagraphForTable("JG")));
      if (_race.IsFieldActive("Nation"))
        table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
          .ConfigureHeaderCell()
          .Add(createHeaderCellParagraphForTable("VB")));
      if (_race.IsFieldActive("Club"))
        table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
          .ConfigureHeaderCell()
          .Add(createHeaderCellParagraphForTable("Verein")));

      for (int i = 1; i <= _race.GetMaxRun(); i++)
        table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
          .ConfigureHeaderCell()
          .Add(createHeaderCellParagraphForTable(string.Format("Zeit-{0}", i))));

      table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
        .ConfigureHeaderCell()
        .Add(createHeaderCellParagraphForTable("Laufzeit")));
      table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
        .ConfigureHeaderCell()
        .Add(createHeaderCellParagraphForTable("Diff [s]")));
      if (_race.IsFieldActive("Percentage"))
        table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
          .ConfigureHeaderCell()
          .Add(createHeaderCellParagraphForTable("Diff [%]")));
      if (_race.IsFieldActive("Points"))
        table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
          .ConfigureHeaderCell()
          .Add(createHeaderCellParagraphForTable("Punkte")));
    }


    protected override void addLineToTable(Table table, string group)
    {
      table.AddCell(new Cell(1, 2)
        .SetBorder(Border.NO_BORDER)
        .SetBorderTop(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThin))
        .SetBorderBottom(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThin))
        //.SetBackgroundColor(PDFHelper.ColorRHBG2)
        );

      table.AddCell(new Cell(1, 3 + _race.GetMaxRun() + _nOptFields)
        .SetBorder(Border.NO_BORDER)
        .SetBorderTop(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThin))
        .SetBorderBottom(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThin))
        //.SetBackgroundColor(PDFHelper.ColorRHBG2)
        .Add(new Paragraph(group)
          .SetPaddingTop(6)
          .SetFont(_pdfHelper.GetFont(RHFont.Bold)).SetFontSize(10)));
    }

    protected override void addCommentLineToTable(Table table, string comment)
    {
      table.AddCell(new Cell(1, 2)
        .SetBorder(Border.NO_BORDER)
        );

      table.AddCell(new Cell(1, 3 + _race.GetMaxRun() + _nOptFields)
        .SetBorder(Border.NO_BORDER)
        .Add(new Paragraph(comment)
          .SetFont(_pdfHelper.GetFont(RHFont.Oblique)).SetFontSize(10)));
    }

    protected override void addSubHeaderToTable(Table table, string group)
    {
      table.AddCell(new Cell(1, 2)
        .SetBorder(Border.NO_BORDER)
        );

      table.AddCell(new Cell(1, 3 + _race.GetMaxRun() + _nOptFields)
        .SetBorder(Border.NO_BORDER)
        .Add(new Paragraph(group)
          .SetPaddingTop(12)
          .SetFont(_pdfHelper.GetFont(RHFont.Bold)).SetFontSize(10)));
    }


    protected override bool addLineToTable(Table table, object data, int i = 0)
    {
      RaceResultItem item = data as RaceResultItem;
      if (item == null)
        return false;

      if (item.ResultCode == RunResult.EResultCode.NotSet)
        return false;

      Color bgColor = ColorConstants.WHITE;
      if (i % 2 == 1)
        bgColor = PDFHelper.ColorRHBG1;

      // Position
      table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).Add(createCellParagraphForTable((string)_positionConverter.Convert(item.Position, typeof(string), null, null))));
      // Startnumber
      table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).Add(createCellParagraphForTable(string.Format("{0}", item.Participant.StartNumber))));
      // Code
      if (_race.IsFieldActive("Code"))
        table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(item.Participant.Participant.CodeOrSvId)));
      // Name
      table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(item.Participant.Participant.Fullname)));
      // Year
      if (_race.IsFieldActive("Year"))
        table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(string.Format("{0}", item.Participant.Year))));
      // VB
      if (_race.IsFieldActive("Nation"))
        table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(item.Participant.Participant.Nation)));
      // Club
      if (_race.IsFieldActive("Club"))
        table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(item.Participant.Club)));

      for (uint j = 1; j <= _race.GetMaxRun(); j++)
      {
        if (item.SubResults.ContainsKey(j))
        {
          string str = (string)_timeConverter.Convert(new object[] { item.SubResults[j].Runtime, item.SubResults[j].RunResultCode }, typeof(string), null, null);
          table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).Add(createCellParagraphForTable(str)));
        }
        else
          table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor));
      }

      // Runtime
      table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).Add(createCellParagraphForTable(string.Format("{0}", item.TotalTime.ToRaceTimeString()))));
      // Diff
      table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).Add(createCellParagraphForTable(string.Format("{0}", item.DiffToFirst.ToRaceTimeString()))));
      if (_race.IsFieldActive("Percentage"))
        table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).Add(createCellParagraphForTable(
          (string)_percentageConverter.Convert(item.DiffToFirstPercentage, typeof(string), null, null))));

      // Points
      if (_race.IsFieldActive("Points"))
        table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).Add(createCellParagraphForTable(formatPoints(item.Points))));

      return true;
    }


    protected override void addLineToTable(Table table, RunResultWithPosition rrwp, string notes, int i = 0)
    {
      Color bgColor = ColorConstants.WHITE;
      if (i % 2 == 1)
        bgColor = PDFHelper.ColorRHBG1;

      // Position
      table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).Add(createCellParagraphForTable("")));
      // Startnumber
      table.AddCell(createCellForTable(TextAlignment.RIGHT).SetBackgroundColor(bgColor).Add(createCellParagraphForTable(string.Format("{0}", rrwp.Participant.StartNumber))));
      // Code
      if (_race.IsFieldActive("Code"))
        table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(rrwp.Participant.Participant.CodeOrSvId)));
      // Name
      table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(rrwp.Participant.Participant.Fullname)));
      // Year
      if (_race.IsFieldActive("Year"))
        table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(string.Format("{0}", rrwp.Participant.Year))));
      // VB
      if (_race.IsFieldActive("Nation"))
        table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(rrwp.Participant.Participant.Nation)));
      // Club
      if (_race.IsFieldActive("Club"))
        table.AddCell(createCellForTable().SetBackgroundColor(bgColor).Add(createCellParagraphForTable(rrwp.Participant.Club)));

      int colSpan = 2 + _race.GetMaxRun();
      if (_race.IsFieldActive("Percentage"))
        colSpan++;
      if (_race.IsFieldActive("Points"))
        colSpan++;

      // Runtime
      table.AddCell(createCellForTable(colSpan, TextAlignment.LEFT).SetBackgroundColor(bgColor).Add(createCellParagraphForTable(notes)));
    }


    protected override Table getResultsTable(List<int> breaks)
    {
      Table table = base.getResultsTable(breaks);

      for (int i = 0; i < _race.GetMaxRun(); i++)
      {
        addNotStartedTable(table, _race.GetRun(i));
        addNotFinishedPart(table, _race.GetRun(i));
        addDisqualifiedTable(table, _race.GetRun(i));
        addPenaltyTable(table, _race.GetRun(i));
      }

      return table;
    }


    protected override void addContent(PdfDocument pdf, Document document)
    {
      base.addContent(pdf, document);

      addStatistic(pdf, document);

      if (WithDiagram)
        addResultsChart(pdf, document);
    }


    protected void addStatistic(PdfDocument pdf, Document document)
    {
      int participants = _race.GetParticipants().Count();
      int particpantsClassified = 0;

      var endresult = _race.GetResultViewProvider().GetView();
      foreach (var o in endresult)
      {
        if (o is RaceResultItem res)
        {
          if (res.Position > 0)
            particpantsClassified++;
        }
      }

      int fontSizeNormal = 10;

      document.Add(
        new Paragraph("Bewerbsstatistik")
        .SetFont(_pdfHelper.GetFont(RHFont.Bold))
        .SetFontSize(fontSizeNormal)
        .SetPaddingTop(12)
      );

      string statistic = string.Format(
        "Gemeldete Teilnehmer: \t{0}\n" +
        "Gewertete Teilnehmer: \t{1}\n" +
        "Ausgeschiedene Teilnehmer: \t{2}\n"
        , participants, particpantsClassified, participants - particpantsClassified
      );

      document.Add(
        new Paragraph(statistic)
        .SetFont(_pdfHelper.GetFont(RHFont.Normal))
        .SetFontSize(fontSizeNormal)
      );


    }

    protected void addResultsChart(PdfDocument pdf, Document document)
    {
      var page = pdf.AddNewPage();

      // Determine the position of the chart
      Rectangle areaChart = new Rectangle(document.GetLeftMargin(), document.GetBottomMargin(),
        page.GetPageSize().GetWidth() - document.GetLeftMargin() - document.GetRightMargin(),
        page.GetPageSize().GetHeight() - document.GetBottomMargin() - document.GetTopMargin());

      // Render the chart (vector format WMF)
      OfflineChart fileHelper = new OfflineChart((int)areaChart.GetWidth(), (int)areaChart.GetHeight());

      //if (false)
      //{
      //  MemoryStream chartStreamWMF = new MemoryStream();
      //  fileHelper.RenderToWmf(chartStreamWMF, _race.GetResultViewProvider());

      //  // Create an iText Image
      //  //WmfImageData imgData = new WmfImageData(chartStreamWMF.ToArray());
      //  WmfImageData imgData = new WmfImageData(@"c:\trash\test.wmf");
      //  var pdfFormxObj = new PdfFormXObject(imgData, pdf);
      //  Image imgChart = new Image(pdfFormxObj);
      //  // Render the image
      //  PdfCanvas pdfCanvas = new PdfCanvas(page);
      //  Canvas canvas = new Canvas(pdfCanvas, areaChart)
      //    .SetHorizontalAlignment(HorizontalAlignment.CENTER)
      //    .Add(imgChart.SetAutoScale(true));
      //}
      //else
      {
        MemoryStream imgStream = new MemoryStream();
        var provider = _race.GetResultViewProvider();
        // Preserve the established chart path when no independent grouping is requested.
        // An explicitly ungrouped report still needs the new overall chart.
        if (Grouping == null || (!string.IsNullOrEmpty(Grouping) && Grouping == provider.ActiveGrouping))
          fileHelper.RenderToImage(imgStream, provider);
        else
          fileHelper.RenderToImage(imgStream, getView());

        // Create an iText Image
        var imgData = new Image(ImageDataFactory.Create(imgStream.ToArray()));
        // Render the image
        PdfCanvas pdfCanvas = new PdfCanvas(page);
        Canvas canvas = new Canvas(pdfCanvas, areaChart)
          .SetHorizontalAlignment(HorizontalAlignment.CENTER)
          .Add(imgData.SetAutoScale(true));
      }


      // WORKAROUND: to let the other pages appear correctly
      document.Add(new AreaBreak(AreaBreakType.NEXT_PAGE));
    }
  }

  public class DSVSchoolRaceResultReport : RaceResultReport
  {
    public DSVSchoolRaceResultReport(Race race) : base(race)
    {
    }

    protected override void addContent(PdfDocument pdf, Document document)
    {
      base.addContent(pdf, document);

      DSVSchoolRaceResultViewProvider resultVP = _race.GetResultViewProvider() as DSVSchoolRaceResultViewProvider;

      if (resultVP.GetDSVRaceCalculationWomen().CalculationValid)
        addPenaltyCalculation(pdf, document, resultVP.GetDSVRaceCalculationWomen(), "Damen/Mädchen");
      if (resultVP.GetDSVRaceCalculationMen().CalculationValid)
        addPenaltyCalculation(pdf, document, resultVP.GetDSVRaceCalculationMen(), "Herren/Buben");
    }


    protected void addPenaltyCalculation(PdfDocument pdf, Document document, DSVRaceCalculation dsvCalc, string subTitle)
    {
      int fontSizeTitle = 16;
      int fontSizeNormal = 9;

      Paragraph createHeaderParagraph(string text)
      {
        return new Paragraph(text).SetFont(_pdfHelper.GetFont(RHFont.Bold)).SetFontSize(fontSizeNormal);
      }
      Paragraph createParagraph(string text)
      {
        return new Paragraph(text).SetFont(_pdfHelper.GetFont(RHFont.Normal)).SetFontSize(fontSizeNormal);
      }

      string formatRang(RaceResultItem rri)
      {
        if (rri.Position > 0)
          return string.Format("{0}", rri.Position);
        else
          return rri.ResultCode.ToString();
      }


      document.Add(new AreaBreak(AreaBreakType.NEXT_PAGE));

      document.Add(
        new Paragraph(string.Format("Zuschlagsberechnung {0}", subTitle))
        .SetFont(_pdfHelper.GetFont(RHFont.Bold))
        .SetFontSize(fontSizeTitle)
        .SetHorizontalAlignment(HorizontalAlignment.CENTER)
        .SetTextAlignment(TextAlignment.CENTER)
      );

      document.Add(
        new Paragraph(string.Format("F-Wert: {0:0.00}", dsvCalc.ValueF))
        .SetFont(_pdfHelper.GetFont(RHFont.Normal))
        .SetFontSize(fontSizeNormal)
      );

      {
        document.Add(
          new Paragraph(string.Format("Die besten 10 klassierten Teilnehmer des Bewerbs:"))
          .SetFont(_pdfHelper.GetFont(RHFont.Normal))
          .SetFontSize(fontSizeNormal)
          .SetHorizontalAlignment(HorizontalAlignment.CENTER)
        );

        var table = new Table(new float[] { 1, 1, 1, 1, 1, 1, 1 })
          .SetFontSize(fontSizeNormal)
          .SetFont(_pdfHelper.GetFont(RHFont.Normal))
          .SetWidth(UnitValue.CreatePercentValue(100))
          .SetBorder(Border.NO_BORDER);

        table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
          .ConfigureHeaderCell()
          .Add(createHeaderParagraph("Rang")));
        table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
          .ConfigureHeaderCell()
          .Add(createHeaderParagraph("Laufzeit")));
        table.AddHeaderCell(createCellForTable(TextAlignment.CENTER)
          .ConfigureHeaderCell()
          .Add(createHeaderParagraph("Code")));
        table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
          .ConfigureHeaderCell()
          .Add(createHeaderParagraph("Name")));
        table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
          .ConfigureHeaderCell()
          .Add(createHeaderParagraph("Listenpunkte")));
        table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
          .ConfigureHeaderCell()
          .Add(createHeaderParagraph("Besten Fünf")));
        table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
          .ConfigureHeaderCell()
          .Add(createHeaderParagraph("Rennpunkte")));

        for (int i = 0; i < dsvCalc.TopTen.Count; i++)
        {
          var item = dsvCalc.TopTen[i];

          Color bgColor = ColorConstants.WHITE;
          if (i % 2 == 1)
            bgColor = PDFHelper.ColorRHBG1;

          table.AddCell(createCellForTable(TextAlignment.RIGHT)
            .SetBackgroundColor(bgColor)
            .Add(createParagraph((string)_positionConverter.Convert(item.RRI.Position, typeof(string), null, null))));

          table.AddCell(createCellForTable(TextAlignment.RIGHT)
            .SetBackgroundColor(bgColor)
            .Add(createParagraph(string.Format("{0}", item.RRI.TotalTime.ToRaceTimeString()))));

          table.AddCell(createCellForTable(TextAlignment.CENTER)
            .SetBackgroundColor(bgColor)
            .Add(createParagraph(item.RRI.Participant.Participant.CodeOrSvId)));
          table.AddCell(createCellForTable()
            .SetBackgroundColor(bgColor)
            .Add(createParagraph(item.RRI.Participant.Participant.Fullname)));

          table.AddCell(createCellForTable(TextAlignment.RIGHT)
            .SetBackgroundColor(bgColor)
            .Add(createParagraph(formatPoints(item.RRI.Participant.Points))));
          if (item.TopFive)
          {
            table.AddCell(createCellForTable(TextAlignment.RIGHT)
              .SetBackgroundColor(bgColor)
              .Add(createParagraph(formatPoints(item.DSVPoints))));
            table.AddCell(createCellForTable(TextAlignment.RIGHT)
              .SetBackgroundColor(bgColor)
              .Add(createParagraph(formatPoints(item.RacePoints))));
          }
          else
          {
            table.AddCell(createCellForTable(TextAlignment.RIGHT)
              .SetBackgroundColor(bgColor)
              );
            table.AddCell(createCellForTable(TextAlignment.RIGHT)
              .SetBackgroundColor(bgColor)
              );
          }
        }

        table.AddCell(createCellForTable(5)
          .SetBorderTop(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThin))
          );
        table.AddCell(createCellForTable(TextAlignment.RIGHT)
          .SetBorderTop(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThin))
          .Add(createParagraph(formatPoints(dsvCalc.PenaltyA))));
        table.AddCell(createCellForTable(TextAlignment.RIGHT)
          .SetBorderTop(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThin))
          .Add(createParagraph(formatPoints(dsvCalc.PenaltyC))));

        table.AddCell(createCellForTable(5));
        table.AddCell(createCellForTable(TextAlignment.RIGHT)
          .Add(createParagraph(">>A<<")));
        table.AddCell(createCellForTable(TextAlignment.RIGHT)
          .Add(createParagraph(">>C<<")));

        document.Add(table);
      }


      {
        document.Add(
          new Paragraph(string.Format("Die besten 5 gestarteten Teilnehmer des Bewerbs (laut Punkteliste):"))
          .SetFont(_pdfHelper.GetFont(RHFont.Normal))
          .SetFontSize(fontSizeNormal)
          .SetHorizontalAlignment(HorizontalAlignment.CENTER)
        );

        var table = new Table(new float[] { 1, 1, 1, 1, 1, 1 })
          .SetFontSize(fontSizeNormal)
          .SetFont(_pdfHelper.GetFont(RHFont.Normal))
          .SetWidth(UnitValue.CreatePercentValue(100))
          .SetBorder(Border.NO_BORDER);

        table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
          .ConfigureHeaderCell()
          .Add(createHeaderParagraph("Rang")));
        table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
          .ConfigureHeaderCell()
          .Add(createHeaderParagraph("Laufzeit")));
        table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
          .ConfigureHeaderCell()
          .Add(createHeaderParagraph("Code")));
        table.AddHeaderCell(createCellForTable(TextAlignment.CENTER)
          .ConfigureHeaderCell()
          .Add(createHeaderParagraph("Name")));
        table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
          .ConfigureHeaderCell()
          .Add(createHeaderParagraph("Listenpunkte")));
        table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
          .ConfigureHeaderCell()
          .Add(createHeaderParagraph("Bewerbsrang")));

        for (int i = 0; i < dsvCalc.TopFiveDSV.Count; i++)
        {
          var item = dsvCalc.TopFiveDSV[i];

          Color bgColor = ColorConstants.WHITE;
          if (i % 2 == 1)
            bgColor = PDFHelper.ColorRHBG1;

          table.AddCell(createCellForTable(TextAlignment.RIGHT)
            .SetBackgroundColor(bgColor)
            .Add(createParagraph(string.Format("{0}", i + 1))));

          table.AddCell(createCellForTable(TextAlignment.RIGHT)
            .SetBackgroundColor(bgColor)
            .Add(createParagraph(string.Format("{0}", item.RRI.TotalTime.ToRaceTimeString()))));

          table.AddCell(createCellForTable(TextAlignment.CENTER)
            .SetBackgroundColor(bgColor)
            .Add(createParagraph(item.RRI.Participant.Participant.CodeOrSvId)));
          table.AddCell(createCellForTable()
            .SetBackgroundColor(bgColor)
            .Add(createParagraph(item.RRI.Participant.Participant.Fullname)));

          table.AddCell(createCellForTable(TextAlignment.RIGHT)
            .SetBackgroundColor(bgColor)
            .Add(createParagraph(formatPoints(item.DSVPoints))));

          table.AddCell(createCellForTable(TextAlignment.RIGHT)
            .SetBackgroundColor(bgColor)
            .Add(createParagraph(formatRang(item.RRI))));
        }

        table.AddCell(createCellForTable(4)
          .SetBorderTop(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThin))
          );
        table.AddCell(createCellForTable(TextAlignment.RIGHT)
          .SetBorderTop(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThin))
          .Add(createParagraph(formatPoints(dsvCalc.PenaltyB))));
        table.AddCell(createCellForTable(TextAlignment.RIGHT)
          .SetBorderTop(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThin)));

        table.AddCell(createCellForTable(4));
        table.AddCell(createCellForTable(TextAlignment.RIGHT)
          .Add(createParagraph(">>B<<")));
        table.AddCell(createCellForTable(TextAlignment.RIGHT));

        document.Add(table);
      }

      {
        var table = new Table(new float[] { 1, 1, 1, 1, 1, 1, 1, 1, 1 })
          .SetFontSize(fontSizeNormal)
          .SetFont(_pdfHelper.GetFont(RHFont.Normal))
          .SetBorder(Border.NO_BORDER);

        table.AddCell(createCellForTable(TextAlignment.LEFT)
          .Add(createParagraph("Berechneter Zuschlag:")));
        table.AddCell(createCellForTable(TextAlignment.RIGHT)
          .Add(createParagraph("(")));
        table.AddCell(createCellForTable(TextAlignment.CENTER)
          .Add(createParagraph(string.Format("{0}", dsvCalc.PenaltyA))));
        table.AddCell(createCellForTable(TextAlignment.CENTER)
          .Add(createParagraph("+")));
        table.AddCell(createCellForTable(TextAlignment.CENTER)
          .Add(createParagraph(string.Format("{0}", dsvCalc.PenaltyB))));
        table.AddCell(createCellForTable(TextAlignment.CENTER)
          .Add(createParagraph("-")));
        table.AddCell(createCellForTable(TextAlignment.CENTER)
          .Add(createParagraph(string.Format("{0}", dsvCalc.PenaltyC))));
        table.AddCell(createCellForTable(TextAlignment.CENTER)
          .Add(createParagraph(") : 10 = ")));
        table.AddCell(createCellForTable(TextAlignment.LEFT)
          .Add(createParagraph(string.Format("{0}", dsvCalc.ExactCalculatedPenalty))));

        table.AddCell(createCellForTable(TextAlignment.LEFT)
          .Add(createParagraph("")));
        table.AddCell(createCellForTable(TextAlignment.RIGHT)
          .Add(createParagraph("")));
        table.AddCell(createCellForTable(TextAlignment.CENTER)
          .Add(createParagraph(">>A<<")));
        table.AddCell(createCellForTable(TextAlignment.CENTER)
          .Add(createParagraph("")));
        table.AddCell(createCellForTable(TextAlignment.CENTER)
          .Add(createParagraph(">>B<<")));
        table.AddCell(createCellForTable(TextAlignment.CENTER)
          .Add(createParagraph("")));
        table.AddCell(createCellForTable(TextAlignment.CENTER)
          .Add(createParagraph(">>C<<")));
        table.AddCell(createCellForTable(TextAlignment.CENTER)
          .Add(createParagraph("")));
        table.AddCell(createCellForTable(TextAlignment.LEFT)
          .Add(createParagraph("")));

        table.AddCell(createCellForTable(TextAlignment.LEFT)
          .Add(createParagraph("Gerundet:")));
        table.AddCell(createCellForTable(7, TextAlignment.RIGHT)
          .Add(createParagraph("")));
        table.AddCell(createCellForTable(TextAlignment.RIGHT)
          .Add(createParagraph(string.Format("{0:0.00}", dsvCalc.CalculatedPenalty))));

        if (dsvCalc.ValueA > 0.0)
        {
          table.AddCell(createCellForTable(TextAlignment.LEFT)
          .Add(createParagraph("Kategorie-Adder:")));
          table.AddCell(createCellForTable(7, TextAlignment.RIGHT)
            .Add(createParagraph("")));
          table.AddCell(createCellForTable(TextAlignment.RIGHT)
            .Add(createParagraph(string.Format("{0:0.00}", dsvCalc.ValueA))));
        }

        if (dsvCalc.ValueZ > 0.0)
        {
          table.AddCell(createCellForTable(TextAlignment.LEFT)
            .Add(createParagraph("Korrekturwert (Z-Wert):")));
          table.AddCell(createCellForTable(7, TextAlignment.RIGHT)
            .Add(createParagraph("")));
          table.AddCell(createCellForTable(TextAlignment.RIGHT)
            .Add(createParagraph(string.Format("{0:0.00}", dsvCalc.ValueZ))));
        }

        table.AddCell(createCellForTable(TextAlignment.LEFT)
          .Add(createParagraph("Punktezuschlag:").SetFont(_pdfHelper.GetFont(RHFont.Bold))));
        table.AddCell(createCellForTable(7, TextAlignment.RIGHT)
          .Add(createParagraph("")));
        table.AddCell(createCellForTable(TextAlignment.RIGHT)
          .Add(createParagraph(string.Format("{0:0.00}", dsvCalc.CalculatedPenaltyWithAdded)).SetFont(_pdfHelper.GetFont(RHFont.Bold))));

        table.AddCell(createCellForTable(TextAlignment.LEFT)
          .Add(createParagraph("Minimumzuschlag:")));
        table.AddCell(createCellForTable(7, TextAlignment.RIGHT)
          .Add(createParagraph("")));
        table.AddCell(createCellForTable(TextAlignment.RIGHT)
          .Add(createParagraph(string.Format("{0:0.00}", dsvCalc.MinPenalty))));

        table.AddCell(createCellForTable(9, TextAlignment.LEFT).Add(createParagraph(" ")));

        table.AddCell(createCellForTable(TextAlignment.LEFT)
          .Add(createParagraph("Angewandter Zuschlag:").SetFont(_pdfHelper.GetFont(RHFont.Bold))));
        table.AddCell(createCellForTable(7, TextAlignment.RIGHT)
          .Add(createParagraph("")));
        table.AddCell(createCellForTable(TextAlignment.RIGHT)
          .Add(createParagraph(string.Format("{0:0.00}", dsvCalc.AppliedPenalty)).SetFont(_pdfHelper.GetFont(RHFont.Bold))));

        document.Add(table);
      }
    }
  }

  public class FISRaceResultReport : RaceResultReport
  {
    public FISRaceResultReport(Race race) : base(race)
    {
    }

    protected override void addContent(PdfDocument pdf, Document document)
    {
      base.addContent(pdf, document);

      FISRaceResultViewProvider resultVP = _race.GetResultViewProvider() as FISRaceResultViewProvider;

      if (resultVP.GetFISRaceCalculation().CalculationValid)
        addPenaltyCalculation(pdf, document, resultVP.GetFISRaceCalculation());
    }


    protected void addPenaltyCalculation(PdfDocument pdf, Document document, FISRaceCalculation fisCalc)
    {
      int fontSizeTitle = 16;
      int fontSizeNormal = 9;

      Paragraph createHeaderParagraph(string text)
      {
        return new Paragraph(text).SetFont(_pdfHelper.GetFont(RHFont.Bold)).SetFontSize(fontSizeNormal);
      }
      Paragraph createParagraph(string text)
      {
        return new Paragraph(text).SetFont(_pdfHelper.GetFont(RHFont.Normal)).SetFontSize(fontSizeNormal);
      }

      string formatRang(RaceResultItem rri)
      {
        if (rri.Position > 0)
          return string.Format("{0}", rri.Position);
        else
          return rri.ResultCode.ToString();
      }


      document.Add(new AreaBreak(AreaBreakType.NEXT_PAGE));

      document.Add(
        new Paragraph("Zuschlagsberechnung")
        .SetFont(_pdfHelper.GetFont(RHFont.Bold))
        .SetFontSize(fontSizeTitle)
        .SetHorizontalAlignment(HorizontalAlignment.CENTER)
        .SetTextAlignment(TextAlignment.CENTER)
      );

      document.Add(
        new Paragraph(string.Format("F-Wert: {0:0}", fisCalc.ValueF))
        .SetFont(_pdfHelper.GetFont(RHFont.Normal))
        .SetFontSize(fontSizeNormal)
      );

      {
        document.Add(
          new Paragraph(string.Format("Die besten 10 klassierten Teilnehmer des Bewerbs:"))
          .SetFont(_pdfHelper.GetFont(RHFont.Normal))
          .SetFontSize(fontSizeNormal)
          .SetHorizontalAlignment(HorizontalAlignment.CENTER)
        );

        var table = new Table(new float[] { 1, 1, 1, 1, 1, 1, 1 })
          .SetFontSize(fontSizeNormal)
          .SetFont(_pdfHelper.GetFont(RHFont.Normal))
          .SetWidth(UnitValue.CreatePercentValue(100))
          .SetBorder(Border.NO_BORDER);

        table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
          .ConfigureHeaderCell()
          .Add(createHeaderParagraph("Rang")));
        table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
          .ConfigureHeaderCell()
          .Add(createHeaderParagraph("Laufzeit")));
        table.AddHeaderCell(createCellForTable(TextAlignment.CENTER)
          .ConfigureHeaderCell()
          .Add(createHeaderParagraph("Code")));
        table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
          .ConfigureHeaderCell()
          .Add(createHeaderParagraph("Name")));
        table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
          .ConfigureHeaderCell()
          .Add(createHeaderParagraph("Listenpunkte")));
        table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
          .ConfigureHeaderCell()
          .Add(createHeaderParagraph("Besten Fünf")));
        table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
          .ConfigureHeaderCell()
          .Add(createHeaderParagraph("Rennpunkte")));

        for (int i = 0; i < fisCalc.TopTen.Count; i++)
        {
          var item = fisCalc.TopTen[i];

          Color bgColor = ColorConstants.WHITE;
          if (i % 2 == 1)
            bgColor = PDFHelper.ColorRHBG1;

          table.AddCell(createCellForTable(TextAlignment.RIGHT)
            .SetBackgroundColor(bgColor)
            .Add(createParagraph((string)_positionConverter.Convert(item.RRI.Position, typeof(string), null, null))));

          table.AddCell(createCellForTable(TextAlignment.RIGHT)
            .SetBackgroundColor(bgColor)
            .Add(createParagraph(string.Format("{0}", item.RRI.TotalTime.ToRaceTimeString()))));

          table.AddCell(createCellForTable(TextAlignment.CENTER)
            .SetBackgroundColor(bgColor)
            .Add(createParagraph(item.RRI.Participant.Participant.CodeOrSvId)));
          table.AddCell(createCellForTable()
            .SetBackgroundColor(bgColor)
            .Add(createParagraph(item.RRI.Participant.Participant.Fullname)));

          table.AddCell(createCellForTable(TextAlignment.RIGHT)
            .SetBackgroundColor(bgColor)
            .Add(createParagraph(formatPoints(item.RRI.Participant.Points))));
          if (item.TopFive)
          {
            table.AddCell(createCellForTable(TextAlignment.RIGHT)
              .SetBackgroundColor(bgColor)
              .Add(createParagraph(formatPoints(item.FISPoints))));
            table.AddCell(createCellForTable(TextAlignment.RIGHT)
              .SetBackgroundColor(bgColor)
              .Add(createParagraph(formatPoints(item.RacePoints))));
          }
          else
          {
            table.AddCell(createCellForTable(TextAlignment.RIGHT)
              .SetBackgroundColor(bgColor)
              );
            table.AddCell(createCellForTable(TextAlignment.RIGHT)
              .SetBackgroundColor(bgColor)
              );
          }
        }

        table.AddCell(createCellForTable(5)
          .SetBorderTop(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThin))
          );
        table.AddCell(createCellForTable(TextAlignment.RIGHT)
          .SetBorderTop(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThin))
          .Add(createParagraph(formatPoints(fisCalc.PenaltyA))));
        table.AddCell(createCellForTable(TextAlignment.RIGHT)
          .SetBorderTop(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThin))
          .Add(createParagraph(formatPoints(fisCalc.PenaltyC))));

        table.AddCell(createCellForTable(5));
        table.AddCell(createCellForTable(TextAlignment.RIGHT)
          .Add(createParagraph(">>A<<")));
        table.AddCell(createCellForTable(TextAlignment.RIGHT)
          .Add(createParagraph(">>C<<")));

        document.Add(table);
      }


      {
        document.Add(
          new Paragraph(string.Format("Die besten 5 gestarteten Teilnehmer des Bewerbs (laut Punkteliste):"))
          .SetFont(_pdfHelper.GetFont(RHFont.Normal))
          .SetFontSize(fontSizeNormal)
          .SetHorizontalAlignment(HorizontalAlignment.CENTER)
        );

        var table = new Table(new float[] { 1, 1, 1, 1, 1, 1 })
          .SetFontSize(fontSizeNormal)
          .SetFont(_pdfHelper.GetFont(RHFont.Normal))
          .SetWidth(UnitValue.CreatePercentValue(100))
          .SetBorder(Border.NO_BORDER);

        table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
          .ConfigureHeaderCell()
          .Add(createHeaderParagraph("Rang")));
        table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
          .ConfigureHeaderCell()
          .Add(createHeaderParagraph("Laufzeit")));
        table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
          .ConfigureHeaderCell()
          .Add(createHeaderParagraph("Code")));
        table.AddHeaderCell(createCellForTable(TextAlignment.CENTER)
          .ConfigureHeaderCell()
          .Add(createHeaderParagraph("Name")));
        table.AddHeaderCell(createCellForTable(TextAlignment.LEFT)
          .ConfigureHeaderCell()
          .Add(createHeaderParagraph("Listenpunkte")));
        table.AddHeaderCell(createCellForTable(TextAlignment.RIGHT)
          .ConfigureHeaderCell()
          .Add(createHeaderParagraph("Bewerbsrang")));

        for (int i = 0; i < fisCalc.TopFiveFIS.Count; i++)
        {
          var item = fisCalc.TopFiveFIS[i];

          Color bgColor = ColorConstants.WHITE;
          if (i % 2 == 1)
            bgColor = PDFHelper.ColorRHBG1;

          table.AddCell(createCellForTable(TextAlignment.RIGHT)
            .SetBackgroundColor(bgColor)
            .Add(createParagraph(string.Format("{0}", i + 1))));

          table.AddCell(createCellForTable(TextAlignment.RIGHT)
            .SetBackgroundColor(bgColor)
            .Add(createParagraph(string.Format("{0}", item.TotalTime.ToRaceTimeString()))));

          table.AddCell(createCellForTable(TextAlignment.CENTER)
            .SetBackgroundColor(bgColor)
            .Add(createParagraph(item.Participant.Participant.CodeOrSvId)));
          table.AddCell(createCellForTable()
            .SetBackgroundColor(bgColor)
            .Add(createParagraph(item.Participant.Participant.Fullname)));

          table.AddCell(createCellForTable(TextAlignment.RIGHT)
            .SetBackgroundColor(bgColor)
            .Add(createParagraph(formatPoints(item.Participant.Points))));

          table.AddCell(createCellForTable(TextAlignment.RIGHT)
            .SetBackgroundColor(bgColor)
            .Add(createParagraph(formatRang(item))));
        }

        table.AddCell(createCellForTable(4)
          .SetBorderTop(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThin))
          );
        table.AddCell(createCellForTable(TextAlignment.RIGHT)
          .SetBorderTop(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThin))
          .Add(createParagraph(formatPoints(fisCalc.PenaltyB))));
        table.AddCell(createCellForTable(TextAlignment.RIGHT)
          .SetBorderTop(new SolidBorder(PDFHelper.ColorRHFG1, PDFHelper.SolidBorderThin)));

        table.AddCell(createCellForTable(4));
        table.AddCell(createCellForTable(TextAlignment.RIGHT)
          .Add(createParagraph(">>B<<")));
        table.AddCell(createCellForTable(TextAlignment.RIGHT));

        document.Add(table);
      }

      {
        var table = new Table(new float[] { 1, 1, 1, 1, 1, 1, 1, 1, 1 })
          .SetFontSize(fontSizeNormal)
          .SetFont(_pdfHelper.GetFont(RHFont.Normal))
          .SetBorder(Border.NO_BORDER);

        table.AddCell(createCellForTable(TextAlignment.LEFT)
          .Add(createParagraph("Berechneter Zuschlag:")));
        table.AddCell(createCellForTable(TextAlignment.RIGHT)
          .Add(createParagraph("(")));
        table.AddCell(createCellForTable(TextAlignment.CENTER)
          .Add(createParagraph(string.Format("{0}", fisCalc.PenaltyA))));
        table.AddCell(createCellForTable(TextAlignment.CENTER)
          .Add(createParagraph("+")));
        table.AddCell(createCellForTable(TextAlignment.CENTER)
          .Add(createParagraph(string.Format("{0}", fisCalc.PenaltyB))));
        table.AddCell(createCellForTable(TextAlignment.CENTER)
          .Add(createParagraph("-")));
        table.AddCell(createCellForTable(TextAlignment.CENTER)
          .Add(createParagraph(string.Format("{0}", fisCalc.PenaltyC))));
        table.AddCell(createCellForTable(TextAlignment.CENTER)
          .Add(createParagraph(") : 10 = ")));
        table.AddCell(createCellForTable(TextAlignment.LEFT)
          .Add(createParagraph(string.Format("{0}", fisCalc.ExactCalculatedPenalty))));

        table.AddCell(createCellForTable(TextAlignment.LEFT)
          .Add(createParagraph("")));
        table.AddCell(createCellForTable(TextAlignment.RIGHT)
          .Add(createParagraph("")));
        table.AddCell(createCellForTable(TextAlignment.CENTER)
          .Add(createParagraph(">>A<<")));
        table.AddCell(createCellForTable(TextAlignment.CENTER)
          .Add(createParagraph("")));
        table.AddCell(createCellForTable(TextAlignment.CENTER)
          .Add(createParagraph(">>B<<")));
        table.AddCell(createCellForTable(TextAlignment.CENTER)
          .Add(createParagraph("")));
        table.AddCell(createCellForTable(TextAlignment.CENTER)
          .Add(createParagraph(">>C<<")));
        table.AddCell(createCellForTable(TextAlignment.CENTER)
          .Add(createParagraph("")));
        table.AddCell(createCellForTable(TextAlignment.LEFT)
          .Add(createParagraph("")));

        table.AddCell(createCellForTable(TextAlignment.LEFT)
          .Add(createParagraph("Gerundet:")));
        table.AddCell(createCellForTable(7, TextAlignment.RIGHT)
          .Add(createParagraph("")));
        table.AddCell(createCellForTable(TextAlignment.RIGHT)
          .Add(createParagraph(string.Format("{0:0.00}", fisCalc.CalculatedPenalty))));

        if (fisCalc.ValueA > 0.0)
        {
          table.AddCell(createCellForTable(TextAlignment.LEFT)
          .Add(createParagraph("Kategorie-Adder:")));
          table.AddCell(createCellForTable(7, TextAlignment.RIGHT)
            .Add(createParagraph("")));
          table.AddCell(createCellForTable(TextAlignment.RIGHT)
            .Add(createParagraph(string.Format("{0:0.00}", fisCalc.ValueA))));
        }

        if (fisCalc.ValueZ > 0.0)
        {
          table.AddCell(createCellForTable(TextAlignment.LEFT)
            .Add(createParagraph("Korrekturwert (Z-Wert):")));
          table.AddCell(createCellForTable(7, TextAlignment.RIGHT)
            .Add(createParagraph("")));
          table.AddCell(createCellForTable(TextAlignment.RIGHT)
            .Add(createParagraph(string.Format("{0:0.00}", fisCalc.ValueZ))));
        }

        table.AddCell(createCellForTable(TextAlignment.LEFT)
          .Add(createParagraph("Punktezuschlag:").SetFont(_pdfHelper.GetFont(RHFont.Bold))));
        table.AddCell(createCellForTable(7, TextAlignment.RIGHT)
          .Add(createParagraph("")));
        table.AddCell(createCellForTable(TextAlignment.RIGHT)
          .Add(createParagraph(string.Format("{0:0.00}", fisCalc.CalculatedPenaltyWithAdded)).SetFont(_pdfHelper.GetFont(RHFont.Bold))));

        table.AddCell(createCellForTable(TextAlignment.LEFT)
          .Add(createParagraph("Minimumzuschlag:")));
        table.AddCell(createCellForTable(7, TextAlignment.RIGHT)
          .Add(createParagraph("")));
        table.AddCell(createCellForTable(TextAlignment.RIGHT)
          .Add(createParagraph(string.Format("{0:0.00}", fisCalc.MinPenalty))));

        table.AddCell(createCellForTable(9, TextAlignment.LEFT).Add(createParagraph(" ")));

        table.AddCell(createCellForTable(TextAlignment.LEFT)
          .Add(createParagraph("Angewandter Zuschlag:").SetFont(_pdfHelper.GetFont(RHFont.Bold))));
        table.AddCell(createCellForTable(7, TextAlignment.RIGHT)
          .Add(createParagraph("")));
        table.AddCell(createCellForTable(TextAlignment.RIGHT)
          .Add(createParagraph(string.Format("{0:0.00}", fisCalc.AppliedPenalty)).SetFont(_pdfHelper.GetFont(RHFont.Bold))));

        document.Add(table);
      }
    }
  }



  public class TeamRaceResultReport : ResultReport
  {
    private readonly int _slot;
    public TeamRaceResultReport(Race race, int slot = 1) : base(race) { _slot = slot; }
    public bool PrintNonConsideredTeamParticipants { get; set; } = true;
    public RaceRun SelectedRun { get; set; }
    public Race Race => _race;
    private TeamRaceResultViewProvider _reportProvider;
    public override void Generate(Stream stream, DateTime? creationDateTime = null)
    {
      if (SelectedRun == null && Grouping == null) { base.Generate(stream, creationDateTime); return; }
      var cfg = Config;
      if (cfg == null) { base.Generate(stream, creationDateTime); return; }
      if (SelectedRun != null && cfg.Modus == PointOrTime.PlacementPointsPerRun)
      { cfg = cfg.Copy(); cfg.Modus = PointOrTime.PlacementPoints; }
      using (var provider = new TeamRaceResultViewProvider(cfg, _slot))
      {
        if (SelectedRun != null) provider.InitRunSnapshot(_race, SelectedRun);
        else provider.Init(_race, _race.GetDataModel());
        provider.ChangeGrouping(Grouping ?? "");
        _reportProvider = provider;
        try { base.Generate(stream, creationDateTime); }
        finally { _reportProvider = null; }
      }
    }
    private TeamRaceResultConfig Config => _race.RaceConfiguration.GetTeamRaceResultConfig(_slot);
    private bool TimeMode => Config == null || Config.IsTimeMode;
    private bool DeficitMode => Config?.Modus == PointOrTime.Deficit;
    private bool ShowPenalty => Config?.HasPossiblePenalty == true && (TimeMode || ModernPoints);
    private int RunCount => SelectedRun != null ? 1 : Math.Max(1, _race.GetMaxRun());
    private string runColumn(int run) => RunCount == 1 ? "Laufzeit" : "Lauf " + run;
    private string timeTotalColumn => DeficitMode ? "Zeit ges." : "Gesamt";
    private string scoreColumn => DeficitMode ? "Rückstand" : TimeMode ? (RunCount == 1 ? "Laufzeit" : "Gesamt") : RunPlacement && !ShowPenalty ? "Gesamt" : "Punkte";
    private string finalColumn => ShowPenalty ? "Gesamt" : scoreColumn;
    private bool RunPlacement => SelectedRun == null && Config?.Modus == PointOrTime.PlacementPointsPerRun;
    private bool ModernPoints => Config?.Modus == PointOrTime.RacePoints || Config?.IsPlacementPoints == true;
    private string runPointsColumn(int run) => "Pkt. L" + run;

    protected override string getReportName() => _slot == 1 ? "Mannschaftswertung" : "Mannschaftswertung_" + _slot;
    protected override string getTitle() =>
      (Config == null ? "Mannschaftswertung" : _race.RaceConfiguration.GetTeamStandingLabel(_slot)).ToUpper(global::System.Globalization.CultureInfo.CurrentCulture)
        + (SelectedRun != null ? $" {SelectedRun.Run}. Durchgang" : "");
    protected override ReportHeader createHeader()
      => new ReportHeader(_pdfDocument, _document, _pdfHelper, _race, getTitle(), _pageMargins, standingRule: ruleText());

    protected override ICollectionView getView()
    {
      return (_reportProvider ?? _race.GetTeamResultsViewProvider(_slot))?.GetView()
        ?? new System.Windows.Data.ListCollectionView(new List<TeamResultViewItem>());
    }

    // One column schema for headers, team rows, member rows, and all colspans.
    private List<string> columns()
    {
      var cols = new List<string> { "Rang", "Stnr" };
      if (_race.IsFieldActive("Code")) cols.Add("Code");
      cols.Add("Teilnehmer");
      if (_race.IsFieldActive("Year")) cols.Add("JG");
      if (_race.IsFieldActive("Nation")) cols.Add("VB");
      if (_race.IsFieldActive("Club")) cols.Add("Verein");
      if (Config != null && (DeficitMode || Config.IsPlacementPoints || Config.Modus == PointOrTime.RacePoints) && Config.ReferenceScope != TeamReferenceScope.Overall)
        cols.Add(Config.ReferenceScopeLabel);
      if (TimeMode)
      {
        for (int run = 1; run <= RunCount; run++) cols.Add(runColumn(run));
        if (DeficitMode)
        {
          if (RunCount > 1) cols.Add(timeTotalColumn);
          cols.Add("Rückstand");
        }
        else if (ShowPenalty && RunCount > 1) cols.Add("Summe");
        if (ShowPenalty) cols.Add("Strafe");
        if (ShowPenalty || (!DeficitMode && RunCount > 1)) cols.Add("Gesamt");
        cols.Add("Diff [s]");
        if (_race.IsFieldActive("Percentage")) cols.Add("Diff [%]");
      }
      else
      {
        if (RunPlacement)
          for (int run = 1; run <= RunCount; run++) cols.Add(runPointsColumn(run));
        cols.Add(scoreColumn);
        if (ShowPenalty) { cols.Add("Strafe"); cols.Add("Gesamt"); }
      }
      return cols;
    }

    private static bool rightAligned(string col)
      => col == "Rang" || col == "Stnr" || col == "JG" || col == "Laufzeit" || col.StartsWith("Lauf ")
        || col == "Zeit ges." || col == "Summe" || col == "Rückstand"
        || col == "Strafe" || col == "Gesamt" || col == "Diff [s]" || col == "Diff [%]" || col == "Punkte" || col.StartsWith("Pkt. L");

    private string referenceText(RaceParticipant participant)
      => Config?.ReferenceScope == TeamReferenceScope.Class ? participant.Class?.Name
        : Config?.ReferenceScope == TeamReferenceScope.Group ? participant.Group?.Name
        : Config?.ReferenceScope == TeamReferenceScope.Category ? participant.Sex?.Name.ToString()
        : Config?.ReferenceScope == TeamReferenceScope.TeamGroup ? _race.GetDataModel().GetTeamAssignment(participant.Participant, _slot)?.Group?.Name ?? "Ohne Angabe" : "";

    // Measure real column content in points; give text columns the remaining space.
    // Avoid the previous excess padding and blanket 7pt font for optional fields.
    private float[] _columnWidths;
    protected override void determineTableFontAndSize()
    {
      base.determineTableFontAndSize();
      _tableFontSize = 9;
      _tableFontSizeHeader = 9;
      _columnWidths = null;
    }

    protected override float[] getTableColumnsWidths()
    {
      if (_columnWidths != null) return _columnWidths;
      var cols = columns();
      var teams = getView().SourceCollection.OfType<TeamResultViewItem>().ToList();
      var members = teams.SelectMany(t => t.RaceResults.OfType<TeamParticipantItem>()).ToList();
      float available = PageSize.A4.GetWidth() - _pageMargins.Left - _pageMargins.Right;
      float width(string text, PdfFont font) => font.GetWidth(text ?? "", _tableFontSize) + 4;
      bool flexible(string c) => c == "Teilnehmer" || c == "Verein" || c == "Klasse" || c == "Gruppe" || c == "Kategorie" || c == "Mannschaftsgruppe";
      float preferred(string c)
      {
        float head = width(c, _tableFontHeader);
        if (c == "Teilnehmer") return Math.Max(head, Math.Max(teams.Select(t => width(t.Name, _tableFontHeader)).DefaultIfEmpty(0).Max(),
          members.Select(m => width(m.Fullname, _tableFont)).DefaultIfEmpty(0).Max()));
        if (c == "Verein") return Math.Max(head, members.Select(m => width(m.Participant.Club, _tableFont)).DefaultIfEmpty(0).Max());
        if (c == "Klasse" || c == "Gruppe" || c == "Kategorie" || c == "Mannschaftsgruppe") return Math.Max(head, members.Select(m => width(referenceText(m.Participant), _tableFont)).DefaultIfEmpty(0).Max());
        if (c == "Code") return Math.Max(head, members.Select(m => width(m.Participant.Participant.CodeOrSvId, _tableFont)).DefaultIfEmpty(0).Max());
        if (c == "VB") return Math.Max(Math.Max(head, width("WWW", _tableFontOblique) + 1),
          members.Select(m => Math.Max(width(m.Participant.Nation, _tableFont), width(m.Participant.Nation, _tableFontOblique)) + 1).DefaultIfEmpty(0).Max());
        if (c == "Rang" || c == "Stnr" || c == "JG") return Math.Max(head, width("9999", _tableFont));
        if (c == "Diff [%]") return Math.Max(head, width("999,99", _tableFont));
        if (RunPlacement && c.StartsWith("Pkt. L"))
        {
          int run = int.Parse(c.Substring(6));
          return Math.Max(head, Math.Max(teams.Select(t => width(t.RunPointCells.ElementAtOrDefault(run), _tableFontHeader)).DefaultIfEmpty(0).Max(),
            members.Select(m => width(m.RunPointCells.ElementAtOrDefault(run), _tableFontOblique)).DefaultIfEmpty(0).Max()));
        }
        if (c == "Punkte" || (!TimeMode && (c == "Strafe" || c == "Gesamt"))) return Math.Max(head, width("(9999,99)", _tableFontOblique));
        return Math.Max(head, width("(99:59,99)", _tableFontOblique));
      }
      float[] sizes;
      while (true)
      {
        sizes = cols.Select(preferred).ToArray();
        float minimum = cols.Select((c, i) => flexible(c) ? Math.Min(sizes[i], c == "Teilnehmer" ? 100f : 55f) : sizes[i]).Sum();
        if (minimum <= available || _tableFontSize <= 7.5f) break;
        _tableFontSize -= 0.5f;
        _tableFontSizeHeader = _tableFontSize;
      }
      float fixedWidth = cols.Select((c, i) => flexible(c) ? 0f : sizes[i]).Sum();
      float flexibleWidth = cols.Select((c, i) => flexible(c) ? sizes[i] : 0f).Sum();
      float minimumFlexible = Math.Min(available * 0.5f, cols.Select((c, i) => flexible(c)
        ? Math.Min(sizes[i], c == "Teilnehmer" ? 100f : 45f) : 0f).Sum());
      if (fixedWidth > available - minimumFlexible)
      {
        // Preserve the federation abbreviation width even in a crowded report.
        int vb = cols.IndexOf("VB");
        float protectedWidth = vb < 0 ? 0 : sizes[vb];
        float target = Math.Max(protectedWidth + 1, available - minimumFlexible);
        float factor = Math.Min(1, (target - protectedWidth) / Math.Max(1, fixedWidth - protectedWidth));
        for (int i = 0; i < sizes.Length; i++)
          if (!flexible(cols[i]) && i != vb) sizes[i] *= factor;
        fixedWidth = cols.Select((c, i) => flexible(c) ? 0f : sizes[i]).Sum();
      }
      float remaining = Math.Max(1, available - fixedWidth);
      if (flexibleWidth > 0)
      {
        for (int i = 0; i < sizes.Length; i++)
          if (flexible(cols[i])) sizes[i] = sizes[i] / flexibleWidth * remaining;
      }
      _columnWidths = sizes;
      return sizes;
    }

    private string ruleText()
    {
      var c = Config;
      if (c == null) return "Mannschaftswertung nicht aktiviert.";
      string size = c.Minimum == c.Maximum ? c.Maximum.ToString() : $"{c.Minimum}–{c.Maximum}";
      if (!TimeMode && !ModernPoints) return $"Mannschaftswertung nach: Punkte (Altregel) · Läufer/Mannschaft: {size}";
      string gender = c.GenderMode == TeamGenderMode.Women ? "nur W" : c.GenderMode == TeamGenderMode.Men ? "nur M"
        : c.GenderMinimum > 0 ? $"je mind. {c.GenderMinimum} W/M" : "beliebig";
      string failure = c.GenderMinimum == 0 ? "" : c.EffectiveQuotaFailure == TeamQuotaFailure.FixedPenalty
        ? (TimeMode ? $", bei Fehlquote +{c.Penalty_TimeInSeconds:0.##} s" : $", bei Fehlquote {c.Penalty_Points:0.##} Strafpkt.")
        : c.EffectiveQuotaFailure == TeamQuotaFailure.NoRanking ? ", bei Fehlquote ohne Wertung" : ", Quote bevorzugt";
      string tie = c.TieBreak == TeamTieBreak.BestIndividual ? "bestes Einzelergebnis"
        : c.TieBreak == TeamTieBreak.BestWomanThenMan ? "beste W-, dann M-Wertung" : "gleicher Rang";
      string countRule = c.Minimum == c.Maximum ? "" : " (mehr zuerst)";
      string mode = DeficitMode ? $"Rückstand ({c.ReferenceScopeLabel})" : TimeMode ? "Zeit"
        : RunPlacement ? $"Platzierungspunkte je Lauf ({c.ReferenceScopeLabel}; Auswahl {(c.RunSelection == TeamRunSelection.PerRun ? "je Lauf" : "nach Summe")}; Ausfall 0 Pkt.)"
        : c.HigherPointsWin ? $"Platzierungspunkte {(SelectedRun != null ? "Lauf " + SelectedRun.Run : "gesamt")} ({c.ReferenceScopeLabel})" : $"Rennpunkte ({c.ReferenceScopeLabel}; F: {_race.RaceConfiguration.ValueF:0.##})";
      return $"Mannschaftswertung nach: {mode} · Läufer/Mannschaft: {size}{countRule} · Zusammensetzung: {gender}{failure} · Gleichstand: {tie}";
    }

    protected override void addHeaderToTable(Table table)
    {
      foreach (var column in columns())
        table.AddHeaderCell(createCellForTable(rightAligned(column) ? TextAlignment.RIGHT : TextAlignment.LEFT)
          .SetPaddingLeft(2).SetPaddingRight(2).ConfigureHeaderCell().Add(createHeaderCellParagraphForTable(column)));
    }

    private void addFullRow(Table table, string text, RHFont font)
    {
      table.AddCell(createCellForTable(columns().Count)
        .Add(createCellParagraphForTable(text, font)).SetPaddingTop(3).SetPaddingBottom(2));
    }

    protected override void addLineToTable(Table table, string group) => addFullRow(table, group, RHFont.Bold);
    protected override void addCommentLineToTable(Table table, string comment) => addFullRow(table, comment, RHFont.Oblique);
    protected override void addSubHeaderToTable(Table table, string group) => addFullRow(table, group, RHFont.Bold);
    protected override void addLineToTable(Table table, RunResultWithPosition rrwp, string notes, int i = 0)
      => throw new NotImplementedException();

    private void addRow(Table table, Dictionary<string, string> values, RHFont font, Color background)
    {
      foreach (var column in columns())
      {
        values.TryGetValue(column, out string value);
        table.AddCell(createCellForTable(rightAligned(column) ? TextAlignment.RIGHT : TextAlignment.LEFT)
          .SetPaddingLeft(2).SetPaddingRight(2).SetBackgroundColor(background).Add(createCellParagraphForTable(value ?? "", font)));
      }
    }

    private string scoreText(double points) => ModernPoints
      ? (points >= 0 && !double.IsInfinity(points) ? points.ToString("0.00") : "–")
      : formatPoints(points);

    private const string PendingResult = "–";

    private string memberTime(TeamParticipantItem item)
    {
      if (item.ResultCode == RunResult.EResultCode.NotSet) return PendingResult;
      if (item.ResultCode != RunResult.EResultCode.Normal) return item.ResultCode.Format();
      return item.Runtime.HasValue ? item.Runtime.ToRaceTimeString() : PendingResult;
    }

    private static string scoredText(string value, TeamParticipantItem item)
      => !item.Consider && !string.IsNullOrWhiteSpace(value) && value != PendingResult && item.ResultCode == RunResult.EResultCode.Normal ? "(" + value + ")" : value;

    private string runTime(TeamParticipantItem item, int run)
    {
      var sub = item.Original.SubResults[(uint)run];
      if (sub == null || sub.RunResultCode == RunResult.EResultCode.NotSet ||
          (sub.RunResultCode == RunResult.EResultCode.Normal && !sub.Runtime.HasValue)) return PendingResult;
      return sub.RunResultCode == RunResult.EResultCode.Normal
        ? (!item.Consider && sub.Runtime.HasValue ? "(" + sub.Runtime.ToRaceTimeString() + ")" : sub.Runtime.ToRaceTimeString()) : sub.RunResultCode.Format();
    }

    private void addMember(Table table, TeamParticipantItem item, int index)
    {
      var p = item.Participant;
      string name = item.Fullname;
      if (!string.IsNullOrWhiteSpace(item.DisqualText)) name += " – " + item.DisqualText;
      var values = new Dictionary<string, string>
      {
        ["Stnr"] = formatStartNumber(p.StartNumber), ["Code"] = p.Participant.CodeOrSvId,
        ["Teilnehmer"] = name, ["JG"] = p.Year == 0 ? "" : p.Year.ToString(),
        ["VB"] = p.Nation, ["Verein"] = p.Club
      };
      if (Config != null && Config.ReferenceScope != TeamReferenceScope.Overall)
        values[Config.ReferenceScopeLabel] = referenceText(p);
      if (TimeMode)
      {
        for (int run = 1; run <= RunCount; run++)
          values[runColumn(run)] = RunCount == 1 ? scoredText(memberTime(item), item) : runTime(item, run);
        if (RunCount > 1 && (DeficitMode || !ShowPenalty)) values[timeTotalColumn] = scoredText(memberTime(item), item);
        if (ShowPenalty && !DeficitMode && RunCount > 1)
          values["Summe"] = scoredText(memberTime(item), item);
        if (DeficitMode) values["Rückstand"] = item.AssignedDeficit.HasValue
          ? scoredText(item.AssignedDeficit.ToRaceTimeString(), item) : "–";
        // Only team rows show the final score when a penalty is possible.
        if (ShowPenalty && DeficitMode) values["Gesamt"] = "";
      }
      else if (RunPlacement)
      {
        for (int run = 1; run <= RunCount; run++) values[runPointsColumn(run)] = item.RunPointCells.ElementAtOrDefault(run) ?? PendingResult;
        string total = scoreText(item.Points);
        values[scoreColumn] = !item.Consider && item.Points >= 0 ? "(" + total + ")" : total;
      }
      else values["Punkte"] = item.ResultCode == RunResult.EResultCode.Normal && item.Runtime.HasValue
        ? scoredText(scoreText(item.Points), item) : memberTime(item);
      addRow(table, values, item.Consider ? RHFont.Normal : RHFont.Oblique,
        index % 2 == 1 ? PDFHelper.ColorRHBG1 : ColorConstants.WHITE);
    }

    private int _teamRowsAdded;
    private Table createTeamBlock()
      => new Table(UnitValue.CreatePercentArray(getTableColumnsWidths()))
        .SetWidth(UnitValue.CreatePercentValue(100)).SetFixedLayout().SetKeepTogether(true)
        .SetMargin(0).SetPadding(0).SetBorder(Border.NO_BORDER);

    private void appendTeamBlock(Table table, Table block)
    {
      table.AddCell(new Cell(1, columns().Count).SetBorder(Border.NO_BORDER)
        .SetPadding(0).SetKeepTogether(true).Add(block));
      _teamRowsAdded++;
    }

    protected override bool addLineToTable(Table table, object data, int i = 0)
    {
      _teamRowsAdded = 0;
      if (!(data is TeamResultViewItem team)) return false;
      var block = createTeamBlock();
      var values = new Dictionary<string, string>
      {
        ["Rang"] = team.Position == 0 ? "" : team.Position.ToString(),
        ["Teilnehmer"] = team.Name
      };
      if (TimeMode)
      {
        if (team.TotalTime.HasValue)
        {
          var selected = team.RaceResults.OfType<TeamParticipantItem>().Where(m => m.Consider).ToList();
          for (int run = 1; run <= RunCount; run++)
          {
            if (RunCount == 1)
              values[runColumn(run)] = ((TimeSpan?)TimeSpan.FromTicks(selected.Sum(m => m.Runtime.Value.Ticks))).ToRaceTimeString();
            else
            {
              var times = selected.Select(m => m.Original.SubResults[(uint)run]).ToList();
              if (times.All(v => v != null && v.RunResultCode == RunResult.EResultCode.Normal && v.Runtime.HasValue))
                values[runColumn(run)] = ((TimeSpan?)TimeSpan.FromTicks(times.Sum(v => v.Runtime.Value.Ticks))).ToRaceTimeString();
            }
          }
          if (DeficitMode && RunCount > 1)
            values[timeTotalColumn] = ((TimeSpan?)TimeSpan.FromTicks(selected.Sum(m => m.Runtime.Value.Ticks))).ToRaceTimeString();
          string raw = ((TimeSpan?)(team.TotalTime.Value - team.PenaltyTime)).ToRaceTimeString();
          if (DeficitMode) values["Rückstand"] = raw;
          else if (ShowPenalty && RunCount > 1) values["Summe"] = raw;
          if (ShowPenalty) values["Strafe"] = ((TimeSpan?)team.PenaltyTime).ToRaceTimeString();
          if (ShowPenalty || (!DeficitMode && RunCount > 1)) values["Gesamt"] = team.TotalTime.ToRaceTimeString();
          values["Diff [s]"] = team.DiffToFirst.ToRaceTimeString();
          if (team.HasDefinedPercentage) values["Diff [%]"] = team.DiffToFirstPercentage.ToString("0.00");
        }
        else values[finalColumn] = team.ResultCode == RunResult.EResultCode.NotSet ? "vorl." : "n. gew.";
      }
      else if (ModernPoints)
      {
        if (RunPlacement)
          for (int run = 1; run <= RunCount; run++) values[runPointsColumn(run)] = team.RunPointCells.ElementAtOrDefault(run) ?? PendingResult;
        if (team.ResultCode == RunResult.EResultCode.Normal)
        {
          values[scoreColumn] = scoreText(ShowPenalty ? team.RawPoints : team.Points);
          if (ShowPenalty)
          {
            values["Strafe"] = (team.PenaltyPoints == 0 ? "" : Config.HigherPointsWin ? "-" : "+") + scoreText(team.PenaltyPoints);
            values["Gesamt"] = scoreText(team.Points);
          }
        }
        else values[finalColumn] = team.ResultCode == RunResult.EResultCode.NotSet ? "vorl." : "n. gew.";
      }
      else values["Punkte"] = scoreText(team.Points);
      addRow(block, values, RHFont.Bold, ColorConstants.WHITE);
      if ((TimeMode && !team.TotalTime.HasValue) || (ModernPoints && team.ResultCode != RunResult.EResultCode.Normal))
        addFullRow(block, (string.IsNullOrEmpty(team.StandingStatus) ? "Nicht gewertet" : team.StandingStatus)
          + (string.IsNullOrWhiteSpace(team.DisqualText) ? "" : ": " + team.DisqualText), RHFont.Oblique);
      var printed = team.RaceResults.OfType<TeamParticipantItem>()
        .Where(member => PrintNonConsideredTeamParticipants || member.Consider).ToList();
      // Keep short teams together; for larger teams keep the title and first two
      // visible participants together, then permit a break between subsequent rows.
      int firstBlockCount = printed.Count <= 3 ? printed.Count : 2;
      for (int index = 0; index < firstBlockCount; index++)
        addMember(block, printed[index], index);
      appendTeamBlock(table, block);
      for (int index = firstBlockCount; index < printed.Count; index++)
      {
        var memberBlock = createTeamBlock();
        addMember(memberBlock, printed[index], index);
        appendTeamBlock(table, memberBlock);
      }
      return true;
    }

    protected override Table getResultsTable(List<int> breaks)
    {
      calcNumOptFields(TimeMode ? new[] { "Points" } : new[] { "Points", "Percentage" });
      determineTableFontAndSize();
      var table = new Table(UnitValue.CreatePercentArray(getTableColumnsWidths()))
        .SetWidth(UnitValue.CreatePercentValue(100)).SetFixedLayout().SetBorder(Border.NO_BORDER)
        .SetPaddingBottom(0).SetMarginBottom(0);
      addHeaderToTable(table);
      if ((_reportProvider ?? _race.GetTeamResultsViewProvider(_slot)) == null)
      {
        addCommentLineToTable(table, "Keine Mannschaftswertung konfiguriert");
        return table;
      }
      var view = getView();
      int row = -1;
      if (view.Groups != null)
      {
        foreach (System.Windows.Data.CollectionViewGroup group in view.Groups)
        {
          addLineToTable(table, group.GetName());
          row++;
          int count = 0;
          foreach (var item in group.Items)
            if (addLineToTable(table, item, count)) { count++; row += _teamRowsAdded; }
          if (count == 0) { addCommentLineToTable(table, "Keine Mannschaften"); row++; }
          breaks.Add(row);
        }
      }
      else
      {
        int count = 0;
        foreach (var item in view.SourceCollection)
          if (addLineToTable(table, item, count)) { count++; row += _teamRowsAdded; }
        if (count == 0) { addCommentLineToTable(table, "Keine Mannschaften"); row++; }
        breaks.Add(row);
      }
      return table;
    }
  }

  class SplitTableAtSpecificRowRenderer : TableRenderer
  {
    private readonly List<int> breakPoints;
    private int amountOfRowsThatAreGoingToBeRendered = 0;

    public SplitTableAtSpecificRowRenderer(Table modelElement, List<int> breakPoints) : base(modelElement)
    {
      this.breakPoints = breakPoints;
    }

    public override IRenderer GetNextRenderer()
    {
      return new SplitTableAtSpecificRowRenderer((Table)modelElement, this.breakPoints);
    }

    public override LayoutResult Layout(LayoutContext layoutContext)
    {
      LayoutResult result = null;
      while (result == null)
        result = AttemptLayout(layoutContext, this.breakPoints);

      for (var index = 0; index < this.breakPoints.Count; index++)
        this.breakPoints[index] -= amountOfRowsThatAreGoingToBeRendered;

      return result;
    }

    private LayoutResult AttemptLayout(LayoutContext layoutContext, List<int> breakPoints)
    {
      LayoutResult layoutResult = base.Layout(layoutContext);
      if (layoutResult.GetStatus() == LayoutResult.FULL || breakPoints.Count == 0)
      {
        this.amountOfRowsThatAreGoingToBeRendered = GetAmountOfRows(layoutResult);
        return layoutResult;
      }

      int breakPointToFix = CalculateBreakPoint(layoutContext);
      if (breakPointToFix >= 0)
      {
        ForceAreaBreak(breakPointToFix);
        this.amountOfRowsThatAreGoingToBeRendered = breakPointToFix - 1;
        return null;
      }

      return layoutResult;
    }


    private int CalculateBreakPoint(LayoutContext layoutContext)
    {
      LayoutResult layoutResultWithoutSplits = AttemptLayout(layoutContext, new List<int>());
      if (layoutResultWithoutSplits == null)
        return int.MinValue;

      int amountOfRowsThatFitWithoutSplit = GetAmountOfRows(layoutResultWithoutSplits);
      int breakPointToFix = int.MinValue;
      foreach (int breakPoint in new List<int>(breakPoints))
      {
        if (breakPoint <= amountOfRowsThatFitWithoutSplit)
        {
          breakPoints.Remove(breakPoint);
          if (breakPoint < amountOfRowsThatFitWithoutSplit && breakPoint > breakPointToFix)
          {
            breakPointToFix = breakPoint;
          }
        }
      }
      return breakPointToFix;
    }

    private void ForceAreaBreak(int rowIndex)
    {
      rowIndex++;
      if (rowIndex >= rows.Count)
        return;

      foreach (CellRenderer cellRenderer in rows[rowIndex])
      {
        if (cellRenderer != null)
        {
          cellRenderer.GetChildRenderers().Insert(0, new AreaBreakRenderer(new AreaBreak(AreaBreakType.NEXT_PAGE)));
          break;
        }
      }
    }

    private static int GetAmountOfRows(LayoutResult layoutResult)
    {
      if (layoutResult.GetSplitRenderer() == null)
        return 0;

      return ((SplitTableAtSpecificRowRenderer)layoutResult.GetSplitRenderer()).rows.Count;
    }
  }


  class ForceSplitTableAtSpecificRowRenderer : TableRenderer
  {
    private readonly List<int> breakPoints;

    public ForceSplitTableAtSpecificRowRenderer(Table modelElement, List<int> breakPoints)
      : base(modelElement)
    {
      this.breakPoints = breakPoints;
    }

    public override IRenderer GetNextRenderer()
    {
      return new ForceSplitTableAtSpecificRowRenderer((Table)modelElement, this.breakPoints);
    }

    public override LayoutResult Layout(LayoutContext layoutContext)
    {
      // If nothing to break => call base class
      if (this.breakPoints.Count == 0)
        return base.Layout(layoutContext);

      // Check whether the rows would fit in the next page, if so, force a manual break
      var rowsOnPage = determineRowsFittingOnPage(layoutContext);
      var renderedRows = rowsOnPage;
      if (rowsOnPage > this.breakPoints[0])
      {
        ForceAreaBreak(this.breakPoints[0]);
        renderedRows = this.breakPoints[0] + 1;
        this.breakPoints.RemoveAt(0);
      }

      // Layout the page
      var result = base.Layout(layoutContext);

      // Adapt the remaining breakpoints
      for (var index = 0; index < this.breakPoints.Count; index++)
        this.breakPoints[index] -= renderedRows;

      return result;
    }

    private int determineRowsFittingOnPage(LayoutContext layoutContext)
    {
      LayoutResult layoutResult = base.Layout(layoutContext);
      if (layoutResult == null)
        return int.MinValue;

      var rows = GetAmountOfRows(layoutResult);
      return rows;
    }

    private int GetAmountOfRows(LayoutResult layoutResult)
    {
      if (layoutResult.GetSplitRenderer() == null)
        return this.rows.Count;

      return ((ForceSplitTableAtSpecificRowRenderer)layoutResult.GetSplitRenderer()).rows.Count;
    }

    private void ForceAreaBreak(int rowIndex)
    {
      rowIndex++;
      if (rowIndex >= rows.Count)
        return;

      foreach (CellRenderer cellRenderer in rows[rowIndex])
      {
        if (cellRenderer != null)
        {
          cellRenderer.GetChildRenderers().Insert(0, new AreaBreakRenderer(new AreaBreak(AreaBreakType.NEXT_PAGE)));
          break;
        }
      }
    }
  }

}
