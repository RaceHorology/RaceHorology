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

using iText.Kernel.Pdf;
using iText.Kernel.Colors;
using iText.Kernel.Events;
using iText.Kernel.Geom;
using iText.Kernel.Pdf.Canvas;
using iText.Layout;
using iText.Layout.Element;
using iText.Layout.Properties;
using iText.Layout.Borders;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RaceHorologyLib
{
  public class EntryFeeReport : PDFRaceReport
  {
    public bool Confirmation { get; set; }
    private readonly bool _controlOnly;
    public FeeGrouping Grouping { get; set; }
    public bool ShowFees { get; set; } = true;
    public bool ShowExempt { get; set; } = true;
    public bool ShowDeposit { get; set; } = true;
    public bool ShowOverview { get; set; } = true;
    public bool ShowControlList { get; set; } = true;
    public bool ShowIndividualSheets { get; set; } = true;
    public bool ShowTeamFees { get; set; } = true;
    public bool PrefillConfirmation { get; set; }
    public bool ShowPaymentStatus { get; set; }
    private EntryFeeSettings _settings;
    private string _sheetHeading;
    private const float SheetHeadingHeight = 32f;
    private float _normalTop;
    private Dictionary<PdfPage, string> _sheetHeadings;

    private sealed class PageEvent : IEventHandler
    {
      private readonly Action<PdfDocumentEvent> _handle;
      public PageEvent(Action<PdfDocumentEvent> handle) { _handle = handle; }
      public void HandleEvent(Event ev) => _handle((PdfDocumentEvent)ev);
    }

    protected override void GenerateImpl(PdfDocument pdf, Document document, DateTime? creationDateTime = null)
    {
      // Use the ordinary race header/footer unchanged. Reserve a small band for
      // the invoice name, and remember it at the moment each page is created.
      determineTableFontAndSize();
      var header = createHeader();
      var footer = createFooter(creationDateTime ?? DateTime.Now);
      float normalTop = header.Height + _pageMargins.Top;
      _normalTop = normalTop;
      float bottom = footer.Height + _pageMargins.Bottom;
      _sheetHeadings = new Dictionary<PdfPage, string>();
      _sheetHeading = null;
      pdf.AddEventHandler(PdfDocumentEvent.START_PAGE, new PageEvent(ev => _sheetHeadings[ev.GetPage()] = _sheetHeading));
      pdf.AddEventHandler(PdfDocumentEvent.END_PAGE, header);
      pdf.AddEventHandler(PdfDocumentEvent.END_PAGE, footer);
      pdf.AddEventHandler(PdfDocumentEvent.END_PAGE, new PageEvent(ev => {
        var page = ev.GetPage();
        if (!_sheetHeadings.TryGetValue(page, out var heading) || string.IsNullOrEmpty(heading)) return;
        var size = page.GetPageSize();
        var area = new Rectangle(size.GetLeft() + _pageMargins.Left,
          size.GetTop() - normalTop - SheetHeadingHeight, size.GetWidth() - _pageMargins.Left - _pageMargins.Right, SheetHeadingHeight);
        var canvas = new PdfCanvas(page.NewContentStreamAfter(), page.GetResources(), pdf);
        new Canvas(canvas, area).Add(new Paragraph(heading).SetFont(_tableFontHeader).SetFontSize(12).SetMargin(0));
        canvas.Release();
      }));
      document.SetMargins(normalTop, _pageMargins.Right, bottom, _pageMargins.Left);
      addContent(pdf, document);
    }
    private readonly Dictionary<Table, int[]> _tableCells = new Dictionary<Table, int[]>();
    private bool effectiveFees => _settings == null ? ShowFees || ShowTeamFees :
      (ShowFees && _settings.ForRace(_race.RaceType).IndividualEnabled) ||
      ((ShowTeamFees || Grouping == FeeGrouping.Team) && _settings.ForRace(_race.RaceType).HasTeamFees && EntryFeeCalculation.Registrations(_race).Count > 0);
    public override void Generate(System.IO.Stream stream, DateTime? creationDateTime = null)
    {
      if (!_controlOnly && !ShowOverview && !ShowControlList && !ShowIndividualSheets)
        throw new InvalidOperationException("Mindestens eine Ausgabe (Gesamtübersicht, Kautions-/Startnummernliste oder Einzelblätter) muss ausgewählt sein.");
      _settings = EntryFeeSettings.Load(_dm);
      _tableCells.Clear();
      base.Generate(stream, creationDateTime);
    }

    public EntryFeeReport(Race race, bool confirmation, bool controlOnly = false) : base(race)
    {
      Confirmation = confirmation;
      _controlOnly = controlOnly;
    }
    protected override string getReportName() => _controlOnly ? "Startnummernkontrolle" :
      !effectiveFees ? "Meldeliste" : Confirmation && ShowIndividualSheets ? "Nenngeldbestätigung" : "Nenngeldaufstellung";
    protected override string getTitle() => getReportName().ToUpper(System.Globalization.CultureInfo.GetCultureInfo("de-DE"));
    private string groupTitle => Grouping == FeeGrouping.Club ? "Verein" : Grouping == FeeGrouping.Nation ? "Verband / Nation" : "Mannschaft";

    private Table table(float[] widths, params string[] labels)
    {
      var t = bodyTable(widths);
      for (int i = 0; i < labels.Length; i++)
      {
        string label = labels[i];
        bool numeric = new[] { "Teilnehmer", "Einzel", "Mannschaft", "Nenngeld", "Kaution", "Offen", "Anzahl", "Betrag", "StNr.", "JG" }.Contains(label);
        // The first column is a label, including when grouping by Mannschaft.
        if (i == 0 && label == "Mannschaft") numeric = false;
        bool centered = label == "Erhalten" || label == "Erstattet";
        t.AddHeaderCell(createCellForTable(centered ? TextAlignment.CENTER : numeric ? TextAlignment.RIGHT : TextAlignment.LEFT)
          .SetBorderBottom(new SolidBorder(0.7f))
          .Add(createHeaderCellParagraphForTable(label)));
      }
      return t;
    }

    private Table bodyTable(float[] widths)
    {
      var t = new Table(UnitValue.CreatePercentArray(widths)).UseAllAvailableWidth()
        .SetMarginTop(0).SetMarginBottom(0);
      _tableCells[t] = new[] { widths.Length, 0 };
      return t;
    }

    // Keep trailing annotations separate from the primary label. A label that
    // consists solely of parentheses (e.g. "(ohne Zuordnung)") stays intact.
    private static List<string> takeTrailingNotes(ref string value)
    {
      var notes = new List<string>();
      value = value ?? "";
      while (value.EndsWith(")", System.StringComparison.Ordinal))
      {
        int depth = 1, start = value.Length - 2;
        for (; start >= 0; start--)
        {
          if (value[start] == ')') depth++;
          else if (value[start] == '(' && --depth == 0) break;
        }
        if (start <= 0 || !char.IsWhiteSpace(value[start - 1])) break;
        var main = value.Substring(0, start).TrimEnd();
        if (main.Length == 0) break;
        notes.Insert(0, value.Substring(start));
        value = main;
      }
      return notes;
    }

    private void cell(Table t, string value, bool right = false, bool bold = false, bool centered = false, bool alert = false, string note = null, bool splitNotes = false)
    {
      var cursor = _tableCells[t];
      int row = cursor[1]++ / cursor[0];
      var background = row % 2 == 1 ? PDFHelper.ColorRHBG1 : ColorConstants.WHITE;
      var notes = splitNotes ? takeTrailingNotes(ref value) : new List<string>();
      if (!string.IsNullOrEmpty(note)) notes.Add(note);
      var paragraph = createCellParagraphForTable(value, bold || alert ? RHFont.Bold : RHFont.Normal);
      if (alert) paragraph.SetFontColor(ColorConstants.RED);
      var c = createCellForTable(centered ? TextAlignment.CENTER : right ? TextAlignment.RIGHT : TextAlignment.LEFT)
        .SetBackgroundColor(background).Add(paragraph);
      addNotes(c, notes);
      if (bold) c.SetBorderTop(new SolidBorder(0.7f));
      t.AddCell(c);
    }

    private void addNotes(Cell c, List<string> notes)
    {
      if (notes.Count > 0)
        c.Add(createCellParagraphForTable(string.Join("\n", notes)
          .Replace("(mehrere Vereine)", "(mehrere\u00A0Vereine)")
          .Replace("(mehrere Verbände/Nationen)", "(mehrere\u00A0Verbände/Nationen)"), RHFont.Oblique)
          .SetFontSize(_tableFontSize - 1.5f).SetMarginTop(0).SetMarginBottom(0));
    }

    private void paymentCell(Table t, decimal due, decimal paid, bool totalLine = false)
    {
      decimal outstanding = Math.Max(0m, due - paid);
      cell(t, money(outstanding), right: true, bold: totalLine, alert: outstanding > 0m);
    }

    private Paragraph text(string s, bool heading = false)
    {
      return new Paragraph(s).SetFont(heading ? _tableFontHeader : _tableFont)
        .SetFontSize(heading ? 13 : 10).SetMarginBottom(7);
    }

    private static string money(decimal amount) => EntryFeeCalculation.Money(amount).Replace(" €", "\u00A0€");

    private Paragraph compactText(string value, bool bold = false)
    {
      return (bold ? createHeaderCellParagraphForTable(value) : createCellParagraphForTable(value))
        .SetMarginTop(0).SetMarginBottom(0);
    }

    private void plainCell(Table t, string value, bool right = false, bool bold = false)
    {
      t.AddCell(createCellForTable(right ? TextAlignment.RIGHT : TextAlignment.LEFT)
        .Add(compactText(value, bold)));
    }

    private void totalRow(Table t, string caption, string calculation, decimal amount,
      bool sumLine = false, float gapBefore = 0)
    {
      // Merge the description and calculation columns when no calculation is
      // shown: the long final caption can use the available width.
      float padding = gapBefore + (sumLine ? 2f : 0f);
      var left = createCellForTable(string.IsNullOrEmpty(calculation) ? 2 : 1, TextAlignment.LEFT)
        .SetPaddingTop(padding).Add(compactText(caption, true));
      t.AddCell(left);
      if (!string.IsNullOrEmpty(calculation))
        t.AddCell(createCellForTable(TextAlignment.RIGHT).SetPaddingTop(padding).Add(compactText(calculation, true)));
      var right = createCellForTable(TextAlignment.RIGHT).SetPaddingTop(padding).Add(compactText(money(amount), true));
      if (sumLine) right.SetBorderTop(new SolidBorder(0.7f));
      t.AddCell(right);
    }

    // Count only units actually charged, not exempt or unassigned bibs.
    // The existing fee calculation already determines that exact amount.
    private static string depositUnits(decimal amount, RaceEntryFees fees) =>
      (fees.DepositAmount > 0m ? amount / fees.DepositAmount : 0m).ToString("0",
        System.Globalization.CultureInfo.GetCultureInfo("de-DE"));

    private static string depositFormula(decimal amount, RaceEntryFees fees) =>
      depositUnits(amount, fees) + "\u00A0x\u00A0" + money(fees.DepositAmount) + "\u00A0=";

    private static void next(Document d) => d.Add(new AreaBreak(AreaBreakType.NEXT_PAGE));

    private Table signature()
    {
      string placeDate = "", signed = "";
      if (PrefillConfirmation)
      {
        var date = _race.DateResultList ?? _race.DateStartList;
        placeDate = string.Join(", ", new[] { _race.AdditionalProperties?.Location, date?.ToString("dd.MM.yyyy") }.Where(v => !string.IsNullOrWhiteSpace(v)));
        var organizer = _race.AdditionalProperties?.Organizer;
        if (!string.IsNullOrWhiteSpace(organizer)) signed = "gez. " + organizer;
      }
      var t = new Table(UnitValue.CreatePercentArray(new float[] { 45, 10, 45 })).UseAllAvailableWidth().SetMarginTop(17);
      Cell line(string value) => new Cell().SetBorder(Border.NO_BORDER).SetBorderBottom(new SolidBorder(0.7f))
        .SetMinHeight(22).SetPadding(2).Add(text(value));
      Cell label(string value) => new Cell().SetBorder(Border.NO_BORDER).SetPadding(2).Add(text(value));
      t.AddCell(line(placeDate)); t.AddCell(label("")); t.AddCell(line(signed));
      t.AddCell(label("Ort, Datum")); t.AddCell(label("")); t.AddCell(label("Unterschrift / Stempel"));
      return t;
    }

    private void addTariffs(Document document, RaceEntryFees fees, bool individual, bool teamFees,
      List<TeamFeeRegistration> registrations)
    {
      if (individual)
      {
        if (fees.IndividualMode == IndividualFeeMode.Flat)
          document.Add(compactText("Nenngeld: " + money(fees.DefaultAmount) + " pro Teilnehmer").SetMarginBottom(3));
        else
        {
          string heading;
          IEnumerable<KeyValuePair<string, string>> entries;
          Dictionary<string, decimal> values;
          if (fees.IndividualMode == IndividualFeeMode.Class)
          {
            heading = "Klasse"; values = fees.Classes;
            entries = _dm.GetParticipantClasses().OrderBy(c => c.SortPos)
              .Select(c => new KeyValuePair<string, string>(c.Id, c.Name));
          }
          else if (fees.IndividualMode == IndividualFeeMode.Group)
          {
            heading = "Gruppe"; values = fees.GroupRates;
            entries = _dm.GetParticipantGroups().OrderBy(c => c.SortPos)
              .Select(c => new KeyValuePair<string, string>(c.Id, c.Name));
          }
          else
          {
            heading = "Kategorie"; values = fees.CategoryRates;
            entries = _dm.GetParticipantCategories().OrderBy(c => c.SortPos)
              .Select(c => new KeyValuePair<string, string>(c.Name.ToString(), c.PrettyName));
          }
          document.Add(compactText("Nenngeld: nach " + heading + " pro Teilnehmer").SetMarginBottom(2));
          var rates = entries.Select(entry => new KeyValuePair<string, decimal>(entry.Value,
            values.TryGetValue(entry.Key, out var rate) ? rate : fees.DefaultAmount))
            .Concat(new[] { new KeyValuePair<string, decimal>("Sonstige / ohne Zuordnung", fees.DefaultAmount) });
          addGroupedTariffs(document, rates);
        }
      }
      if (teamFees)
      {
        foreach (var scoring in registrations.GroupBy(r => new { r.ScoringId, r.ScoringName }))
        {
          var rates = scoring.Select(r => fees.TeamFee(r.ScoringId, r.TeamId)).Distinct().ToList();
          string title = "Mannschaftsnenngeld" + (registrations.Select(r => r.ScoringId).Distinct().Count() > 1 ? " (" + scoring.Key.ScoringName + ")" : "");
          if (rates.Count == 1)
            document.Add(compactText(title + ": " + money(rates[0]) + " pro Mannschaft").SetMarginBottom(3));
          else
          {
            document.Add(compactText(title + " pro Mannschaft:").SetMarginBottom(2));
            addGroupedTariffs(document, scoring.Select(r => new KeyValuePair<string, decimal>(r.Label,
              fees.TeamFee(r.ScoringId, r.TeamId))), splitNotes: true);
          }
        }
      }
    }

    private void addGroupedTariffs(Document document, IEnumerable<KeyValuePair<string, decimal>> rates, bool splitNotes = false)
    {
      var grouped = bodyTable(new float[] { 1.4f, 8.6f }).SetMarginBottom(4);
      foreach (var rate in rates.GroupBy(r => r.Value).OrderBy(g => g.Key))
      {
        plainCell(grouped, money(rate.Key), true);
        var labels = rate.Select(r => {
          string label = r.Key;
          var notes = splitNotes ? takeTrailingNotes(ref label) : new List<string>();
          return new { Label = label, Notes = notes };
        }).ToList();
        if (labels.All(l => l.Notes.Count == 0))
          plainCell(grouped, string.Join(", ", labels.Select(l => l.Label)));
        else
        {
          // Keep the rate grouped while placing each annotation below its team.
          var cellWithNotes = createCellForTable();
          foreach (var label in labels)
          {
            cellWithNotes.Add(compactText(label.Label));
            addNotes(cellWithNotes, label.Notes);
          }
          grouped.AddCell(cellWithNotes);
        }
      }
      document.Add(grouped);
    }

    protected override void addContent(PdfDocument pdf, Document document)
    {
      var settings = _settings;
      var fees = settings.ForRace(_race.RaceType);
      var registrations = EntryFeeCalculation.Registrations(_race);
      bool deposit = ShowDeposit && fees.HasDeposit;
      bool showTeams = (ShowTeamFees || Grouping == FeeGrouping.Team) && fees.HasTeamFees && registrations.Count > 0;
      bool showIndividual = ShowFees && fees.IndividualEnabled;
      bool showFees = showIndividual || showTeams;
      decimal total(FeeInvoice g) => (showIndividual ? g.IndividualTotal : 0m) + (showTeams ? g.TeamTotal : 0m);
      decimal paid(FeeInvoice g) => (showIndividual ? g.IndividualPaid : 0m) + (showTeams ? g.TeamPaid : 0m);
      var all = EntryFeeCalculation.Calculate(_race, settings, Grouping, registrations);
      // The control list remains organized by the actual bib-distributing
      // organization. For per-bib deposits the invoice also shows each charge.
      var controlGrouping = deposit ? EntryFeeCalculation.DepositGrouping(fees, Grouping) :
        Grouping == FeeGrouping.Team ? FeeGrouping.Club : Grouping;
      var controlGroups = controlGrouping == Grouping ? all : EntryFeeCalculation.Calculate(_race, settings, controlGrouping, registrations);
      string controlTitle = controlGrouping == FeeGrouping.Club ? "Verein" : "Verband / Nation";
      bool perBib = deposit && fees.DepositMode == DepositMode.PerBib;
      // Fixed organizational deposits remain outside team invoices. Individual
      // bib deposits can be allocated exactly once even in a team report.
      bool invoiceDeposit = deposit && (Grouping != FeeGrouping.Team || perBib);
      var feeExemptPeople = new HashSet<RaceParticipant>(_race.GetParticipants()
        .Where(p => fees.IndividualEnabled && settings.IsParticipantExempt(p, fees, registrations)));
      var depositExemptPeople = new HashSet<RaceParticipant>(_race.GetParticipants()
        .Where(p => deposit && EntryFeeCalculation.DepositPersonExempt(settings, fees, p, registrations)));
      int exemptCount(FeeInvoice g) => g.Participants.Count(feeExemptPeople.Contains);
      int depositExemptCount(FeeInvoice g) => g.Participants.Count(depositExemptPeople.Contains);
      bool allExempt(FeeInvoice g) => g.Participants.Count > 0 && exemptCount(g) == g.Participants.Count;
      bool include(FeeInvoice g) => g.IsDepositOnly ? invoiceDeposit && g.Deposit > 0m :
        g.IsTeamOnly ? ShowExempt || !g.IsTeamOnlyExempt :
        ShowExempt || !allExempt(g) || (showTeams && g.TeamTotal > 0) || (invoiceDeposit && g.Deposit > 0);
      string exemptionLabel(int count, int size, string kind)
      {
        return count == size ? kind : count + "\u00A0von\u00A0" + size + "\u00A0" + kind;
      }
      string exemptionNotes(FeeInvoice g, bool depositNotes)
      {
        var labels = new List<string>();
        int size = g.Participants.Count;
        int n = showIndividual ? exemptCount(g) : 0;
        int k = depositNotes ? depositExemptCount(g) : 0;
        if (g.IsTeamOnlyExempt) labels.Add("Mannschaftsnenngeld befreit");
        if (n > 0) labels.Add(exemptionLabel(n, size, "nenngeldbefreit"));
        if (k > 0) labels.Add(exemptionLabel(k, size, "kautionsbefreit"));
        bool partial = (n > 0 && n < size) || (k > 0 && k < size);
        return labels.Count == 0 ? "" : "(" + string.Join(partial ? ";\n" : "; ", labels) + ")";
      }
      string exemptionSentence(FeeInvoice g, int count, string kind)
      {
        if (count == g.Participants.Count)
        {
          string subject = g.Name == "(ohne Zuordnung)" ? "Alle Teilnehmer dieser Gruppe" :
            Grouping == FeeGrouping.Club ? "Die Teilnehmer des Vereins" :
            Grouping == FeeGrouping.Nation ? "Die Teilnehmer des Verbands / der Nation" : "Die Teilnehmer der Mannschaft";
          return subject + " sind " + kind + ".";
        }
        return count + "\u00A0von\u00A0" + g.Participants.Count + "\u00A0Teilnehmern" +
          (count == 1 ? " ist " : " sind ") + kind + ".";
      }
      var invoices = all.Where(g => include(g) && (!g.IsTeamOnly || showTeams)).ToList();
      controlGroups = controlGroups.Where(g => !g.IsTeamOnly && !g.IsDepositOnly && (ShowExempt || !allExempt(g) || (deposit && g.Deposit > 0))).ToList();
      // One physical bib must appear only once on the issue/return list, even
      // when different participants or organizations share its number.
      var controlBibs = controlGroups.ToDictionary(g=>g,g=>new List<uint>());
      bool sharedControlBib = false;
      foreach (var bibGroup in controlGroups.SelectMany(g=>g.Bibs.Select(bib=>new { Invoice=g, Bib=bib })).GroupBy(x=>x.Bib).OrderBy(g=>g.Key))
      {
        var candidates = bibGroup.Select(x=>x.Invoice).ToList();
        if (candidates.Count>1) sharedControlBib = true;
        var target = candidates.FirstOrDefault(g=>g.ParticipantDeposit.Keys.Any(p=>p.StartNumber==bibGroup.Key)) ?? candidates[0];
        controlBibs[target].Add(bibGroup.Key);
      }
      bool started = false, paymentWarningPrinted = false;
      void beginSection() { if (started) next(document); started = true; }
      void paymentWarning()
      {
        if (!ShowPaymentStatus || paymentWarningPrinted) return;
        paymentWarningPrinted = true;
        decimal unallocated = EntryFeeCalculation.UnallocatedPayment(_race,settings);
        if (unallocated>0m)
          document.Add(compactText("Nicht verrechnete Vorauszahlungen: "+money(unallocated)+" – Meldeliste und Zahlungen prüfen.",true)
            .SetFontColor(ColorConstants.RED).SetMarginTop(4));
      }
      if (!_controlOnly && ShowOverview)
      {
        beginSection();
        document.Add(text("Gesamtübersicht nach " + groupTitle, true));
        addTariffs(document, fees, showIndividual, showTeams, registrations);
        var columns = new List<string> { groupTitle, "Teilnehmer" };
        var widths = new List<float> { 4, 1.35f };
        if (showIndividual && showTeams) { columns.Add("Einzel"); widths.Add(1.5f); }
        if (showTeams) { columns.Add("Mannschaft"); widths.Add(1.5f); }
        if (showFees)
        {
          columns.Add("Nenngeld"); widths.Add(1.5f);
          if (ShowPaymentStatus) { columns.Add("Offen"); widths.Add(1.5f); }
        }
        if (invoiceDeposit)
        {
          columns.Add("Kaution"); widths.Add(1.5f);
          if (ShowPaymentStatus) { columns.Add("Offen"); widths.Add(1.5f); }
        }
        var overview = table(widths.ToArray(), columns.ToArray());
        foreach (var g in invoices)
        {
          cell(overview, g.Name, note: exemptionNotes(g, deposit), splitNotes: true); cell(overview, g.Participants.Count.ToString(), true);
          if (showIndividual && showTeams) cell(overview, money(g.IndividualTotal), true);
          if (showTeams) cell(overview, money(g.TeamTotal), true);
          if (showFees)
          {
            cell(overview, money(total(g)), true);
            if (ShowPaymentStatus) paymentCell(overview, total(g), paid(g));
          }
          if (invoiceDeposit)
          {
            cell(overview, money(g.Deposit), true);
            if (ShowPaymentStatus) paymentCell(overview, g.Deposit, g.DepositPaid);
          }
        }
        cell(overview, "Gesamt", false, true); cell(overview, invoices.Sum(g => g.Participants.Count).ToString(), true, true);
        if (showIndividual && showTeams) cell(overview, money(invoices.Sum(g => g.IndividualTotal)), true, true);
        if (showTeams) cell(overview, money(invoices.Sum(g => g.TeamTotal)), true, true);
        if (showFees)
        {
          cell(overview, money(invoices.Sum(g => total(g))), true, true);
          if (ShowPaymentStatus) paymentCell(overview, invoices.Sum(g => total(g)), invoices.Sum(g => paid(g)), true);
        }
        if (invoiceDeposit)
        {
          cell(overview, money(invoices.Sum(g => g.Deposit)), true, true);
          if (ShowPaymentStatus) paymentCell(overview, invoices.Sum(g => g.Deposit), invoices.Sum(g => g.DepositPaid), true);
        }
        document.Add(overview);
        if (deposit && controlGrouping != Grouping)
          document.Add(compactText(perBib ? "Die Kautionsliste ist nach " + controlTitle + " gruppiert." :
            "Die Startnummernkaution wird nach " + controlTitle + " abgerechnet.").SetMarginTop(4));
        if (ShowPaymentStatus && settings.PaymentMigrationPending)
          document.Add(compactText("Alte Zahlvermerke: gespeicherte Beträge vor Verwendung prüfen und die Konfiguration speichern.").SetMarginTop(4));
        paymentWarning();
      }

      if (_controlOnly || ShowControlList)
      {
        beginSection();
        document.Add(text(deposit ? "Kautionsliste" : "Startnummernliste", true));
        if (deposit)
        {
          decimal depositTotal = controlGroups.Sum(g => g.Deposit);
          string unit = fees.DepositMode == DepositMode.PerBib ? "Startnummern" :
            controlTitle == "Verein" ? "Vereine" : "Verbände/Nationen";
          string rate = "Kaution: " + money(fees.DepositAmount) +
            (fees.DepositMode == DepositMode.PerBib ? " pro Startnummer" : " pro " + controlTitle);
          string sum = "Gesamt: " + depositUnits(depositTotal, fees) + "\u00A0" + unit +
            " x " + money(fees.DepositAmount) + " = " + money(depositTotal);
          var controlHeading = bodyTable(new float[] { 40, 60 }).SetMarginBottom(5);
          plainCell(controlHeading, rate);
          plainCell(controlHeading, sum, true, true);
          document.Add(controlHeading);
        }
        var control = deposit ? table(new float[] { 2.5f, 0.8f, 1.3f, 1, 3.8f, 1 }, controlTitle, "Anzahl", "Kaution", "Erhalten", "Startnummern", "Erstattet") :
          table(new float[] { 2.5f, 0.8f, 6 }, controlTitle, "Anzahl", "Startnummern");
        foreach (var g in controlGroups.Where(g => g.Participants.Count > 0))
        {
          cell(control, g.Name, note: exemptionNotes(g, deposit), splitNotes: true);
          cell(control, controlBibs[g].Count.ToString(), true);
          if (deposit)
          {
            cell(control, money(g.Deposit), true);
            string received = g.Deposit <= 0m ? "–" :
              g.DepositPaid == g.Deposit ? "[ X ]" : g.DepositPaid > 0m ? "[    ]\n" + money(g.DepositPaid) : "[    ]";
            cell(control, received, centered: true);
          }
          cell(control, string.Join("    ", controlBibs[g]));
          if (deposit) cell(control, g.Deposit > 0 ? "[    ]" : "–", centered: true);
        }
        cell(control, "Gesamt", bold: true);
        cell(control, controlBibs.Values.Sum(bibs => bibs.Count).ToString(), true, true);
        if (deposit) { cell(control, money(controlGroups.Sum(g => g.Deposit)), true, true); cell(control, "", bold: true); }
        cell(control, "", bold: true);
        if (deposit) cell(control, "", bold: true);
        document.Add(control);
        if (sharedControlBib)
          document.Add(compactText("Mehrfach zugeordnete Startnummern sind in dieser Liste nur einmal aufgeführt.").SetMarginTop(4));
        if (deposit && settings.PaymentMigrationPending)
          document.Add(compactText("Alte Zahlvermerke: bereits erhaltene Kautionen vor Verwendung prüfen.").SetMarginTop(4));
        if (deposit && controlGroups.Any(g => g.DepositPaid > 0m && g.DepositPaid < g.Deposit))
          document.Add(compactText("Ein Betrag unter „Erhalten“ bezeichnet eine bereits erhaltene Teilkaution.").SetMarginTop(4));
        paymentWarning();
      }
      if (_controlOnly) return;

      foreach (var g in ShowIndividualSheets ? invoices : Enumerable.Empty<FeeInvoice>())
      {
        _sheetHeading = (g.IsTeamOnly || g.IsDepositOnly ? "" : groupTitle + ": ") + g.Name;
        document.SetTopMargin(_normalTop + SheetHeadingHeight);
        bool wasStarted = started;
        int previousPages = pdf.GetNumberOfPages();
        beginSection();
        if (pdf.GetNumberOfPages() > 0 && (!wasStarted || pdf.GetNumberOfPages() > previousPages))
          _sheetHeadings[pdf.GetPage(pdf.GetNumberOfPages())] = _sheetHeading;
        if (ShowPaymentStatus && settings.PaymentMigrationPending)
          document.Add(compactText("Alte Zahlvermerke: vorab erhaltene Beträge bitte prüfen.").SetMarginBottom(4));
        bool showBibDeposit = perBib && !g.IsTeamOnly && !g.IsDepositOnly;
        var detailColumns = new List<string> { "StNr.", "Name", "JG", "Klasse" };
        var detailWidths = new List<float> { 1, 4, 1.2f, showBibDeposit && showIndividual ? 2.4f : 3 };
        if (showIndividual) { detailColumns.Add(showBibDeposit ? "Nenngeld" : "Betrag"); detailWidths.Add(1.5f); }
        if (showBibDeposit) { detailColumns.Add("Kaution"); detailWidths.Add(1.5f); }
        var details = table(detailWidths.ToArray(),detailColumns.ToArray());
        bool markPaid = ShowPaymentStatus && showIndividual && g.IndividualPaid > 0m && g.IndividualPaid < g.IndividualTotal;
        bool markDepositPaid = ShowPaymentStatus && showBibDeposit && g.DepositPaid > 0m && g.DepositPaid < g.Deposit;
        bool missingBib = false, sharedBib = false;
        int exemptDeposits = depositExemptCount(g);
        foreach (var p in g.Participants)
        {
          decimal due = EntryFeeCalculation.Individual(settings, fees, p, registrations);
          var paymentNotes = new List<string>();
          if (markPaid && g.ParticipantPaid.TryGetValue(p, out var upfront) && upfront > 0m)
            paymentNotes.Add(upfront >= due ? "(vorab bezahlt)" : "(vorab erhalten: " + money(upfront) + ")");
          decimal bibDue = g.ParticipantDeposit.TryGetValue(p,out var assigned) ? assigned : 0m;
          if (markDepositPaid && g.ParticipantDepositPaid.TryGetValue(p,out var bibUpfront) && bibUpfront>0m)
            paymentNotes.Add(bibUpfront>=bibDue ? "(Kaution vorab bezahlt)" : "(Kaution vorab erhalten: "+money(bibUpfront)+")");
          cell(details, formatStartNumber(p.StartNumber), true);
          cell(details, p.Fullname, note: string.Join("\n", paymentNotes));
          cell(details, p.Year == 0 ? "" : p.Year.ToString(), true); cell(details, p.Class?.Name ?? "");
          if (showIndividual) cell(details, money(due), true);
          if (showBibDeposit)
          {
            bool exempt = depositExemptPeople.Contains(p);
            if (!exempt && p.StartNumber==0) missingBib = true;
            if (!exempt && p.StartNumber>0 && bibDue==0m) sharedBib = true;
            cell(details, exempt || bibDue>0m ? money(bibDue) : "–", true);
          }
        }
        if (g.IsDepositOnly)
          document.Add(text("Die Kaution wird für diese Organisation gemeinsam abgerechnet. Zugehörige Startnummern: " +
            string.Join("    ", g.DepositMembers.Where(p => p.StartNumber > 0).Select(p => p.StartNumber).Distinct().OrderBy(n => n))));
        else if (!g.IsTeamOnly)
        {
          document.Add(details);
          if (missingBib) document.Add(compactText("–: Noch keine Startnummer zugewiesen.").SetMarginTop(3));
          if (sharedBib) document.Add(compactText("–: Kaution für eine mehrfach zugeordnete Startnummer wird nur einmal berechnet.").SetMarginTop(3));
        }
        else
          document.Add(text("Mannschaftsmitglieder: " + string.Join("; ", g.TeamMembers.OrderBy(p => p.StartNumber).Select(p => p.Fullname + " (" + (Grouping == FeeGrouping.Club ? p.Club : p.Nation) + ")")) +
            ". Einzelnenngelder und Startnummern sind bei den jeweiligen " + (Grouping == FeeGrouping.Club ? "Vereinen" : "Verbänden/Nationen") + " aufgeführt."));
        var exemptTeamLabels = new List<string>();
        if (showTeams && g.TeamCharges.Count > 0)
        {
          document.Add(compactText("Mannschaftsmeldungen", true).SetMarginLeft(4).SetMarginTop(6).SetMarginBottom(2));
          var teamTable = bodyTable(new float[] { 8.5f, 1.5f });
          foreach (var team in g.TeamCharges)
          {
            string caption = team.Key;
            var teamNotes = takeTrailingNotes(ref caption);
            if (g.ExemptTeamCharges.Contains(team.Key))
            {
              int index = teamNotes.FindLastIndex(n => n == "(nenngeldbefreit)");
              if (index >= 0) teamNotes.RemoveAt(index);
              exemptTeamLabels.Add(string.Join(" ", new[] { caption }.Concat(teamNotes)));
            }
            if (ShowPaymentStatus && g.TeamPaid > 0m && g.TeamPaid < g.TeamTotal &&
              g.TeamPaidAmounts.TryGetValue(team.Key, out var upfront) && upfront > 0m)
              teamNotes.Add(upfront >= team.Value ? "(vorab bezahlt)" : "(vorab erhalten: " + money(upfront) + ")");
            cell(teamTable, caption, note: string.Join("\n", teamNotes)); cell(teamTable, money(team.Value), true);
          }
          document.Add(teamTable);
        }
        var totals = new Div().SetKeepTogether(true).SetPadding(0).SetMarginLeft(0).SetMarginRight(0).SetMarginTop(7);
        bool hasInvoiceDeposit = invoiceDeposit && !g.IsTeamOnly;
        bool hasInvoiceFees = showFees && !g.IsDepositOnly;
        if (hasInvoiceFees || hasInvoiceDeposit)
        {
          // Use the entire available width, matching the right edge of the
          // participant and team amounts rather than inline caption/amount text.
          var summary = bodyTable(new float[] { 5.2f, 3.3f, 1.5f }).SetMarginBottom(4);
          if (hasInvoiceFees) totalRow(summary, "Nenngeld gesamt:", "", total(g), sumLine: !hasInvoiceDeposit);
          if (hasInvoiceDeposit)
          {
            totalRow(summary, "Startnummernkaution:", depositFormula(g.Deposit, fees), g.Deposit, sumLine: !hasInvoiceFees);
            if (hasInvoiceFees) totalRow(summary,
              ShowPaymentStatus && paid(g) + g.DepositPaid > 0m ? "Gesamtbetrag:" : "Gesamtbetrag bei Ausgabe:", "", total(g) + g.Deposit, sumLine: true);
          }
          decimal paidFee = hasInvoiceFees ? paid(g) : 0m;
          decimal paidDeposit = hasInvoiceDeposit ? g.DepositPaid : 0m;
          if (ShowPaymentStatus && paidFee + paidDeposit > 0m)
          {
            bool firstPayment = true;
            void paymentRow(string caption, decimal amount)
            {
              if (amount <= 0m) return;
              totalRow(summary, caption, "", amount, gapBefore: firstPayment ? 7f : 0f);
              firstPayment = false;
            }
            if (showIndividual) paymentRow("Einzelnenngeld vorab erhalten:", g.IndividualPaid);
            if (showTeams) paymentRow("Mannschaftsnenngeld vorab erhalten:", g.TeamPaid);
            paymentRow("Startnummernkaution vorab erhalten:", paidDeposit);
            totalRow(summary, "Bei Startnummernausgabe noch zu entrichten:", "",
              total(g) + (hasInvoiceDeposit ? g.Deposit : 0m) - paidFee - paidDeposit, sumLine: true);
          }
          totals.Add(summary);
        }
        if (g.IsTeamOnlyExempt)
          totals.Add(text("Die Mannschaft ist vom Mannschaftsnenngeld befreit."));
        else if (exemptTeamLabels.Count > 0)
          totals.Add(text("Vom Mannschaftsnenngeld befreit: " + string.Join("; ", exemptTeamLabels) + "."));
        var exemptionSentences = new List<string>();
        if (showIndividual && exemptCount(g)>0)
          exemptionSentences.Add(exemptionSentence(g, exemptCount(g), "nenngeldbefreit"));
        if (deposit && exemptDeposits>0)
          exemptionSentences.Add(exemptionSentence(g, exemptDeposits, "kautionsbefreit"));
        if (exemptionSentences.Count > 0)
          totals.Add(text(string.Join("\n", exemptionSentences)));
        if (deposit && !invoiceDeposit && !g.IsTeamOnly && !g.IsDepositOnly)
          totals.Add(text("Die Festkaution wird getrennt nach "+controlTitle+" abgerechnet."));
        if (hasInvoiceDeposit && g.Deposit > 0)
          totals.Add(text("Die Kaution wird bei Rückgabe der Startnummern erstattet."));
        if (Confirmation && (hasInvoiceFees || hasInvoiceDeposit))
        {
          bool hasPrepayment = ShowPaymentStatus && (paid(g) > 0m || (hasInvoiceDeposit && g.DepositPaid > 0m));
          totals.Add(text(hasPrepayment ?
            "Der Erhalt des Gesamtbetrags einschließlich der vorab geleisteten Zahlungen wird bestätigt." :
            "Der Erhalt des oben genannten Betrags wird bestätigt."));
          totals.Add(signature());
        }
        if (hasInvoiceFees || hasInvoiceDeposit || (deposit && !g.IsTeamOnly && !g.IsDepositOnly)) document.Add(totals);
      }
      if (!started)
      {
        document.Add(text("Keine Einträge für die gewählten Ausgabeoptionen."));
      }
    }
  }
}
