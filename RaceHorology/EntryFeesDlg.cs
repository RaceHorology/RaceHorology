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

using RaceHorologyLib;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;

namespace RaceHorology
{
  // Uses the standard WPF combo box template and its scrollable popup. Clicking
  // a check option changes the mark, not the selected summary or popup state.
  public class FeeCheckDropdown : ComboBox
  {
    private readonly ComboBoxItem _summary = new ComboBoxItem();
    private readonly List<CheckBox> _checks = new List<CheckBox>();
    private readonly Dictionary<CheckBox, ComboBoxItem> _optionItems = new Dictionary<CheckBox, ComboBoxItem>();
    public event EventHandler Changed;
    public FeeCheckDropdown(string caption)
    {
      MaxDropDownHeight = 250;
      Margin = new Thickness(5);
      HorizontalContentAlignment = HorizontalAlignment.Left;
      _summary.Content = caption;
      Items.Add(_summary);
      SelectedIndex = 0;
      _summary.IsEnabled = false;
    }
    public CheckBox AddOption(string caption, bool? value)
    {
      var check = new CheckBox { Content = caption, IsChecked = value, Margin = new Thickness(2) };
      var item = new ComboBoxItem { Content = check, HorizontalContentAlignment = HorizontalAlignment.Stretch };
      item.PreviewMouseLeftButtonDown += (s, e) => {
        e.Handled = true;
        if (check.IsEnabled) check.IsChecked = check.IsChecked != true;
      };
      item.PreviewMouseLeftButtonUp += (s, e) => e.Handled = true;
      item.PreviewKeyDown += (s, e) => {
        if (e.Key == Key.Space && check.IsEnabled) { check.IsChecked = check.IsChecked != true; e.Handled = true; }
      };
      check.Checked += (s, e) => Changed?.Invoke(this, EventArgs.Empty);
      check.Unchecked += (s, e) => Changed?.Invoke(this, EventArgs.Empty);
      check.Indeterminate += (s, e) => Changed?.Invoke(this, EventArgs.Empty);
      Items.Add(item);
      _checks.Add(check); _optionItems[check] = item;
      return check;
    }
    public List<string> SelectedOptions() => _checks.Where(c => c.IsChecked == true).Select(c => (string)c.Content).ToList();
    public void AddSearch(bool always = false, Action<string> filter = null)
    {
      if (!always && filter == null && _checks.Count < 12) return;
      var search = new TextBox { MinWidth = 235, Margin = new Thickness(2), ToolTip = "Einträge suchen" };
      var panel = new StackPanel();
      panel.Children.Add(new TextBlock { Text = "Suchen", Margin = new Thickness(2) });
      panel.Children.Add(search);
      var item = new ComboBoxItem { Content = panel, Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Stretch };
      // The text box must receive mouse/key input without selecting a combo item.
      item.PreviewMouseLeftButtonDown += (s, e) => { if (!search.IsKeyboardFocusWithin) { search.Focus(); e.Handled = true; } };
      search.PreviewMouseLeftButtonUp += (s, e) => e.Handled = true;
      IsTextSearchEnabled = false;
      StaysOpenOnEdit = true;
      search.TextChanged += (s, e) => {
        string query=search.Text.Trim();
        if (filter != null) { filter(query); return; }
        foreach (var pair in _optionItems)
        {
          var visibility=((string)pair.Key.Content).IndexOf(query, global::System.StringComparison.CurrentCultureIgnoreCase)>=0 ? Visibility.Visible : Visibility.Collapsed;
          if (pair.Value.Visibility!=visibility) pair.Value.Visibility=visibility;
        }
      };
      DropDownClosed += (s, e) => search.Clear();
      Items.Insert(1, item);
    }
    public void AddBulkSelection(Action<bool> command = null)
    {
      // Commands are not check options: they never enter SelectedOptions().
      var separator = new Separator { Margin = new Thickness(3) };
      Items.Insert(1, new ComboBoxItem { Content = separator, IsEnabled = false });
      foreach (bool select in new[] { false, true })
      {
        var item = new ComboBoxItem { Content = select ? "Alle auswählen" : "Alle abwählen" };
        Action apply = () => {
          if (command != null) command(select);
          else foreach (var check in _checks.Where(c => c.IsEnabled)) check.IsChecked = select;
        };
        item.PreviewMouseLeftButtonDown += (s, e) => { e.Handled = true; apply(); };
        item.PreviewMouseLeftButtonUp += (s, e) => e.Handled = true;
        item.PreviewKeyDown += (s, e) => {
          if (e.Key == Key.Space || e.Key == Key.Enter) { e.Handled = true; apply(); }
        };
        Items.Insert(1, item);
      }
    }
    public void AddSeparator()
    {
      var separator = new Separator { Margin = new Thickness(3, 3, 3, 3) };
      Items.Add(new ComboBoxItem { Content = separator, IsEnabled = false, Padding = new Thickness(0), HorizontalContentAlignment = HorizontalAlignment.Stretch });
    }
    public void SetCaption(string caption) { if (!Equals(_summary.Content,caption)) _summary.Content = caption; }
  }

  // Data-bound list with recycled containers. Even a large roster only creates
  // visual checkboxes for the rows currently visible in the popup.
  public sealed class FeeVirtualRow : INotifyPropertyChanged
  {
    public string Caption { get; set; }
    public bool Enabled { get; private set; }
    public bool? State { get; private set; }
    public string Hint { get; private set; }
    public Action<bool> Apply { get; set; }
    public event PropertyChangedEventHandler PropertyChanged;
    public void Update(bool enabled, bool? state, string hint)
    {
      if (Enabled != enabled) { Enabled = enabled; notify(nameof(Enabled)); }
      if (State != state) { State = state; notify(nameof(State)); }
      if (Hint != hint) { Hint = hint; notify(nameof(Hint)); }
    }
    private void notify(string property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
    public void Toggle()
    {
      if (Enabled) Apply(State != true);
      // Restore the bound state even if the command made no change.
      notify(nameof(State));
    }
  }

  // A single host in the native ComboBox popup keeps the virtualized list
  // separate from the ComboBox's selection. Do not select or close the popup
  // when a mouse event bubbles up from its embedded list or scrollbar.
  public sealed class FeeVirtualListHost : ComboBoxItem
  {
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { e.Handled = true; }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { e.Handled = true; }
  }

  public sealed class FeeVirtualDropdown : FeeCheckDropdown
  {
    private readonly List<FeeVirtualRow> _rows;
    private readonly Action<bool> _bulk;
    private bool _built;
    public FeeVirtualDropdown(string caption, List<FeeVirtualRow> rows, Action<bool> bulk) : base(caption)
    {
      _rows = rows; _bulk = bulk;
      // The regular search and command rows take additional vertical space.
      // The embedded list is still bounded to 250 DIP for virtualization.
      MaxDropDownHeight = 380;
      DropDownOpened += (sender,args) => {
        if (_built) return;
        _built = true;
        buildPopup();
      };
    }
    private void buildPopup()
    {
      var list = new ListBox { MaxHeight = 250, MinWidth = 330, BorderThickness = new Thickness(0), ItemsSource = _rows };
      ScrollViewer.SetCanContentScroll(list, true);
      ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
      VirtualizingPanel.SetIsVirtualizing(list, true);
      VirtualizingPanel.SetVirtualizationMode(list, VirtualizationMode.Recycling);
      list.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(VirtualizingStackPanel)));
      var check = new FrameworkElementFactory(typeof(CheckBox));
      check.SetValue(FrameworkElement.MarginProperty, new Thickness(2));
      check.SetBinding(ContentControl.ContentProperty, new Binding(nameof(FeeVirtualRow.Caption)));
      check.SetBinding(UIElement.IsEnabledProperty, new Binding(nameof(FeeVirtualRow.Enabled)));
      check.SetBinding(ToggleButton.IsCheckedProperty, new Binding(nameof(FeeVirtualRow.State)) { Mode = BindingMode.OneWay });
      check.SetBinding(FrameworkElement.ToolTipProperty, new Binding(nameof(FeeVirtualRow.Hint)));
      check.SetValue(ToolTipService.ShowOnDisabledProperty, true);
      check.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((sender,args) => {
        if (sender is CheckBox box && box.DataContext is FeeVirtualRow row) row.Toggle();
        args.Handled = true;
      }));
      list.ItemTemplate = new DataTemplate { VisualTree = check };
      // Use the identical native search and bulk-command rows as the other
      // fee dropdowns. Only the roster itself is backed by a virtualized list.
      // A plain host template prevents the whole list from looking selected.
      var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
      presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
      var host = new FeeVirtualListHost {
        Content = list, Focusable = false, IsTabStop = false,
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        Template = new ControlTemplate(typeof(FeeVirtualListHost)) { VisualTree = presenter }
      };
      Items.Add(host);
      var view = CollectionViewSource.GetDefaultView(_rows);
      string query = "";
      view.Filter = item => ((FeeVirtualRow)item).Caption.IndexOf(query, global::System.StringComparison.CurrentCultureIgnoreCase) >= 0;
      AddBulkSelection(_bulk);
      AddSearch(true, value => {
        query = value;
        view.Refresh();
      });
    }
  }

  public class EntryFeesConfigurationUC : UserControl
  {
    private readonly AppDataModel _dm;
    private readonly Race _race;
    private readonly CultureInfo _culture = CultureInfo.GetCultureInfo("de-DE");
    private bool _dirty, _loading, _synchronizing, _reviewed, _refreshQueued, _teamRateChanged, _migrationPending;
    private EntryFeeSettings _settings;
    private RaceEntryFees _draft, _renderedTariffs;
    private readonly Dictionary<FeeKind,List<FeeUnit>> _paymentCatalog = new Dictionary<FeeKind,List<FeeUnit>>();
    private List<string> _cachedReview;
    private Dictionary<string,string> _clubNames, _nationNames, _teamNames;
    private StackPanel _root, _editor;
    private CheckBox _individual, _team, _deposit;
    private TextBox _defaultAmount, _teamAmount, _depositAmount;
    private ComboBox _individualMode, _depositMode;
    private ContentControl _rateContent;
    private TextBlock _reviewHint;
    private Button _reviewButton, _cancelPending;
    private readonly Dictionary<FeeKind, ContentControl> _exemptionRows = new Dictionary<FeeKind, ContentControl>();
    private readonly Dictionary<FeeKind, ContentControl> _paymentRows = new Dictionary<FeeKind, ContentControl>();
    private readonly Dictionary<IndividualFeeMode, List<KeyValuePair<string,TextBox>>> _fields =
      new Dictionary<IndividualFeeMode,List<KeyValuePair<string,TextBox>>>();
    private readonly Dictionary<IndividualFeeMode,FrameworkElement> _tables = new Dictionary<IndividualFeeMode,FrameworkElement>();
    private readonly Dictionary<string,PendingPayment> _pending = new Dictionary<string,PendingPayment>();
    private Dictionary<string,string> _loadedRoster;
    private Dictionary<string,Dictionary<string,FeeReviewRow>> _reviewRowsAtLoad;
    private string _loadedConfig;
    private string Scope => _race?.RaceType.ToString();
    private IEnumerable<Race> Races => _race == null ? _dm.GetRaces().AsEnumerable() : new[] { _race }.AsEnumerable();
    public bool HasChanges => _dirty;
    public bool HasLocal
    {
      get
      {
        if (_race == null) return false;
        try { var s = EntryFeeSettings.Load(_dm); return s.HasOverride(_race.RaceType)||s.HasPaymentOverride(_race.RaceType); }
        catch (Exception) { return false; }
      }
    }
    private sealed class PendingPayment
    {
      public FeeKind Kind;
      public string Race, Key;
      public bool Paid;
    }
    private sealed class Choice
    {
      public CheckBox Check;
      public FeeVirtualRow VirtualRow;
      public List<FeeUnit> Units;
      public Action<bool> Apply;
      public string Caption, ToolTip;
      public bool Enabled;
      public bool? State;
    }
    private sealed class UnitState
    {
      public bool Enabled;
      public bool? Selected;
      public decimal Received;
    }
    public EntryFeesConfigurationUC(AppDataModel dm, Race race)
    {
      _dm=dm; _race=race;
      IsVisibleChanged += (s,e) => {
        if (!IsVisible) return;
        if (!_dirty) reload();
        else if (_reviewHint!=null) { _paymentCatalog.Clear(); _cachedReview=null; if(rosterChangedSinceLoad()) _reviewed=false; updateReview(); }
      };
      if (IsVisible) reload();
    }
    public void ResetChanges() { _dirty=false; reload(); }
    public void UseGlobal()
    {
      if (_race != null && HasLocal)
      {
        var settings=EntryFeeSettings.Load(_dm);
        FeeSections.Ensure(settings,_dm);
        var beforeEdit=FeeSections.ReviewRows(_race,settings);
        settings.SetOverride(_race.RaceType,null); settings.ClearPaymentOverride(_race.RaceType);
        settings.Sections.RebaseReview(_race,settings,beforeEdit,false);
        settings.Save(_dm);
      }
      ResetChanges();
    }
    private void changed()
    {
      if (!_loading && !_synchronizing) _dirty=true;
    }
    private Dictionary<string,string> roster()
    {
      // Ignore result, run and points changes. Reject concurrent roster edits on save.
      return Races.ToDictionary(r=>r.RaceType.ToString(),r=>Newtonsoft.Json.JsonConvert.SerializeObject(r.GetParticipants()
        .OrderBy(p=>p.Id).Select(p=>new { p.Id,p.Name,p.Firstname,p.Year,p.Club,p.Nation,Class=p.Class?.Id,Group=p.Group?.Id,
          Sex=p.Sex?.Name.ToString(), Team=p.Team==null?null:EntryFeeCalculation.TeamSelectionId(p.Team),p.StartNumber })));
    }
    private bool rosterChangedSinceLoad()
    {
      var current=roster();
      return current.Count!=_loadedRoster.Count||current.Any(p=>!_loadedRoster.TryGetValue(p.Key,out var value)||value!=p.Value);
    }
    private void reload()
    {
      _loading=true;
      try
      {
        _loadedConfig=_dm.GetDB().GetKeyValue(EntryFeeSettings.StorageKey);
        _settings=EntryFeeSettings.Load(_dm);
        _migrationPending=_settings.Sections==null && !string.IsNullOrEmpty(_loadedConfig);
        FeeSections.Ensure(_settings,_dm);
        _draft=(_race==null?_settings.Global:_settings.ForRace(_race.RaceType)).Copy();
        _pending.Clear(); _reviewed=false; _teamRateChanged=false; _loadedRoster=roster();
        _reviewRowsAtLoad=Races.ToDictionary(r=>r.RaceType.ToString(),r=>FeeSections.ReviewRows(r,_settings));
        _paymentCatalog.Clear();_cachedReview=null;_renderedTariffs=null;
        var people=_race==null?_dm.GetParticipants().ToList():_race.GetParticipants().Select(p=>p.Participant).ToList();
        _clubNames=people.Where(p=>!string.IsNullOrWhiteSpace(p.Club)).GroupBy(p=>FeeUnit.Org(p.Club)).ToDictionary(g=>g.Key,g=>g.First().Club.Trim());
        _nationNames=people.Where(p=>!string.IsNullOrWhiteSpace(p.Nation)).GroupBy(p=>FeeUnit.Org(p.Nation)).ToDictionary(g=>g.Key,g=>g.First().Nation.Trim());
        _teamNames=EntryFeeCalculation.TeamChoices(_dm).ToDictionary(t=>FeeUnit.TeamId(t.ScoringId,t.SelectionId),t=>t.Label);
        _root=new StackPanel(); Content=_root;
        var header=new DockPanel { Height=25 };
        var h=new Label { Content="Nenngelder und Startnummernkaution" };
        DockPanel.SetDock(h,Dock.Left); header.Children.Add(h); header.Children.Add(new Separator());
        _root.Children.Add(header);
        _editor=new StackPanel { Margin=new Thickness(10,0,5,0) };
        _root.Children.Add(_editor);
        buildEditor();
        _dirty=false;
      }
      catch (Exception ex) { _draft=null; Content=new TextBlock { Text="Nenngelder konnten nicht geladen werden: "+ex.Message,TextWrapping=TextWrapping.Wrap }; }
      finally { _loading=false; }
    }
    private StackPanel row(Panel parent)
    {
      var r=new StackPanel { Orientation=Orientation.Horizontal, Margin=new Thickness(0,2,0,2) }; parent.Children.Add(r); return r;
    }
    private CheckBox check(string caption,bool value)
    {
      var c=new CheckBox { Content=caption,IsChecked=value, VerticalAlignment=VerticalAlignment.Center, Margin=new Thickness(0,0,8,0) };
      c.Checked+=(s,e)=>changed(); c.Unchecked+=(s,e)=>changed(); return c;
    }
    private TextBox money(decimal? amount)
    {
      var t=new TextBox { Text=amount?.ToString("F2",_culture)??"",Width=70,Margin=new Thickness(3),
        VerticalContentAlignment=VerticalAlignment.Center,HorizontalContentAlignment=HorizontalAlignment.Right };
      string lastText=t.Text;
      t.TextChanged+=(s,e)=>changed();
      t.LostKeyboardFocus+=(s,e)=>{ if(t.Text!=lastText){lastText=t.Text;queueRefresh();} };
      return t;
    }
    private TextBlock label(string caption) => new TextBlock { Text=caption,Margin=new Thickness(3),VerticalAlignment=VerticalAlignment.Center };
    private ComboBox combo(string[] items,int selected)
    {
      var c=new ComboBox { ItemsSource=items,SelectedIndex=selected,Margin=new Thickness(3),VerticalAlignment=VerticalAlignment.Center };
      c.SelectionChanged+=(s,e)=>changed(); return c;
    }
    private StackPanel fieldGroup(CheckBox enabled)
    {
      var content=new StackPanel { Margin=new Thickness(3) };
      var group=new GroupBox { Header=enabled,Content=content,Margin=new Thickness(0,3,0,5) };
      _editor.Children.Add(group);
      Action refresh=()=>content.Visibility=enabled.IsChecked==true?Visibility.Visible:Visibility.Collapsed;
      enabled.Checked+=(s,e)=>{refresh();queueRefresh();}; enabled.Unchecked+=(s,e)=>{refresh();queueRefresh();};
      refresh(); return content;
    }
    private void addSelections(Panel parent,FeeKind kind)
    {
      var exemption=new ContentControl(); var payment=new ContentControl();
      parent.Children.Add(exemption); parent.Children.Add(payment);
      _exemptionRows[kind]=exemption; _paymentRows[kind]=payment;
    }
    private void buildEditor()
    {
      _fields.Clear(); _tables.Clear(); _exemptionRows.Clear(); _paymentRows.Clear();
      _individual=check("Nenngelder",_draft.IndividualEnabled);
      var group=fieldGroup(_individual); var line=row(group);
      _defaultAmount=money(_draft.DefaultAmount);
      _individualMode=combo(new[]{"Einheitlich","Klasse","Gruppe","Kategorie"},(int)_draft.IndividualMode);
      line.Children.Add(label("Nenngelder nach"));line.Children.Add(_individualMode);line.Children.Add(_defaultAmount);line.Children.Add(label("€ pro Teilnehmer"));
      _rateContent=new ContentControl { Margin=new Thickness(20,0,0,2),HorizontalAlignment=HorizontalAlignment.Left };
      group.Children.Add(_rateContent);
      _defaultAmount.TextChanged+=(s,e)=>refreshRateDefaults();
      _individualMode.SelectionChanged+=(s,e)=>{refreshRateDefaults();showRates();queueRefresh();};
      _individual.Checked+=(s,e)=>showRates(); _individual.Unchecked+=(s,e)=>showRates(); showRates();
      addSelections(group,FeeKind.Individual);

      _team=check("Mannschaftsnenngelder",_draft.TeamEnabled);
      group=fieldGroup(_team);line=row(group);
      _teamAmount=money(_draft.TeamRates.TryGetValue(EntryFeeSettings.DefaultScoringId,out var rate)?rate:0m);
      _teamAmount.TextChanged+=(s,e)=>{if(!_loading) _teamRateChanged=true;};
      line.Children.Add(_teamAmount);line.Children.Add(label("€ pro Mannschaft"));
      if (_dm.GetTeams().Count==0 && !_draft.TeamEnabled)
        _editor.Children[_editor.Children.Count-1].Visibility=Visibility.Collapsed;
      addSelections(group,FeeKind.Team);

      _deposit=check("Startnummernkaution",_draft.DepositMode!=DepositMode.None);
      group=fieldGroup(_deposit);line=row(group);
      _depositAmount=money(_draft.DepositAmount);
      _depositMode=combo(new[]{"pro Startnummer","Festbetrag pro Verein","Festbetrag pro Verband/Nation"},
        _draft.DepositMode==DepositMode.Fixed?1:_draft.DepositMode==DepositMode.FixedNation?2:0);
      line.Children.Add(_depositAmount);line.Children.Add(label("€"));line.Children.Add(_depositMode);
      _depositMode.SelectionChanged+=(s,e)=>queueRefresh();
      addSelections(group,FeeKind.Deposit);

      var reviewRow=new DockPanel { Margin=new Thickness(0,2,0,2) }; _editor.Children.Add(reviewRow);
      _reviewHint=new TextBlock { TextWrapping=TextWrapping.Wrap,Margin=new Thickness(3),VerticalAlignment=VerticalAlignment.Center };
      _reviewButton=new Button { Content="Änderungen überprüfen",Padding=new Thickness(5,1,5,1),Margin=new Thickness(5,2,0,2),VerticalAlignment=VerticalAlignment.Center };
      DockPanel.SetDock(_reviewButton,Dock.Left); reviewRow.Children.Add(_reviewButton);reviewRow.Children.Add(_reviewHint);
      _cancelPending=new Button { Content="Ungültige Zahlungsauswahl zurücksetzen",Margin=new Thickness(5,2,0,2),Padding=new Thickness(5,1,5,1),Visibility=Visibility.Collapsed };
      _editor.Children.Add(_cancelPending);
      _cancelPending.Click+=(s,e)=>{foreach(var id in invalidPendingIds()) _pending.Remove(id);changed();refreshSelections(true);};
      _reviewButton.Click+=(s,e)=>review();
      refreshSelections();
    }
    private void queueRefresh()
    {
      if (_loading||_synchronizing||_refreshQueued) return;
      _refreshQueued=true;
      Dispatcher.BeginInvoke(new Action(()=>{
        _refreshQueued=false;
        if (_draft!=null && IsVisible) refreshSelections();
      }),System.Windows.Threading.DispatcherPriority.Background);
    }
    private bool sectionEnabled(FeeKind kind) => kind==FeeKind.Individual?_draft.IndividualEnabled:
      kind==FeeKind.Team?_draft.TeamEnabled:_draft.DepositMode!=DepositMode.None;
    private void refreshSelections(bool force=false)
    {
      // Only regenerate the changed section. An untouched textbox losing focus
      // or switching to a dropdown must not destroy the whole editor.
      try { applyTariffs(); }
      catch (FormatException) { return; }
      foreach (var kind in FeeSections.Kinds)
      {
        if (!force && _renderedTariffs!=null && FeeSections.SameTariff(_renderedTariffs,_draft,kind)) continue;
        _paymentCatalog.Remove(kind);
        if (sectionEnabled(kind))
        {
          _exemptionRows[kind].Content=selectionRow(kind,false);
          _paymentRows[kind].Content=selectionRow(kind,true);
        }
        else
        {
          _exemptionRows[kind].Content=null;_paymentRows[kind].Content=null;
        }
      }
      _renderedTariffs=_draft.Copy();
      updateReview();
    }
    private List<FeeUnit> paymentUnits(FeeKind kind)
    {
      if(!_paymentCatalog.TryGetValue(kind,out var catalog)) _paymentCatalog[kind]=catalog=units(kind,true);
      return catalog;
    }
    private List<FeeUnit> units(FeeKind kind,bool payment)
    {
      var result=new List<FeeUnit>();
      foreach (var r in Races)
      {
        var fees=_settings.ForRace(r.RaceType);
        if (_race==null && kind==FeeKind.Deposit && fees.DepositMode!=_draft.DepositMode) continue;
        // For exemption selection, use the global rule when editing globally.
        // For actual receipts, use the real race tariff/exemptions.
        if (!payment && _race==null)
          fees.IndependentExemptions[kind]=_settings.Sections.Rules(null,kind);
        result.AddRange(FeeSections.Units(r,_settings,fees,kind,payment));
      }
      if (_race==null)
      {
        if (kind==FeeKind.Team)
        {
          foreach(var team in EntryFeeCalculation.TeamChoices(_dm))
            if (!result.Any(u=>u.Key==EntryFeeCalculation.teamKey(team)))
            {
              var unit=FeeUnit.ForTeam(team);unit.Race=null;unit.Due=0m;result.Add(unit);
            }
        }
        else
        {
          var registered=new HashSet<string>(_dm.GetRaces().SelectMany(r=>r.GetParticipants()).Select(p=>p.Id));
          foreach(var p in _dm.GetParticipants().Where(p=>!registered.Contains(p.Id)))
          {
            var unit=FeeUnit.ForUnregistered(p);
            if (kind==FeeKind.Deposit && _draft.DepositMode!=DepositMode.PerBib)
            {
              var basis=_draft.DepositMode==DepositMode.Fixed?FeeGrouping.Club:FeeGrouping.Nation;
              var name=basis==FeeGrouping.Club?p.Club:p.Nation;
              unit=FeeUnit.ForOrganization(basis,string.IsNullOrWhiteSpace(name)?"(ohne Zuordnung)":name.Trim());
              if (result.Any(u=>u.Key==unit.Key)) continue;
            }
            if (kind==FeeKind.Deposit && _draft.DepositMode==DepositMode.PerBib && payment) unit.Key="B:inactive:"+unit.Key;
            result.Add(unit);
          }
        }
      }
      return result;
    }
    // The enum and race prefix cannot contain the separator; the full identity
    // remains intact. These keys are transient only, never persisted.
    private string pendingId(FeeKind kind,FeeUnit unit) => pendingId(kind,unit.Race.RaceType.ToString(),unit.Key);
    private string pendingId(FeeKind kind,string race,string key) => ((int)kind).ToString(CultureInfo.InvariantCulture)+"|"+race+"|"+key;
    private decimal existingPayment(FeeKind kind,FeeUnit unit)
    {
      if (unit.Race==null) return 0m;
      return _settings.Sections.ReceiptAmount(unit.Race.RaceType.ToString(),kind,unit.Key,_race==null);
    }
    private void stage(FeeKind kind,IEnumerable<FeeUnit> units,bool paid)
    {
      foreach (var u in units)
      {
        if (u.Race==null || u.Due<=0m) continue;
        var id=pendingId(kind,u);
        var previous=existingPayment(kind,u);
        if (!paid && previous==0m && !_pending.ContainsKey(id)) continue;
        if (paid && (_pending.TryGetValue(id,out var staged)?staged.Paid:previous>=u.Due)) continue;
        if (!paid && previous==0m) _pending.Remove(id);
        else _pending[id]=new PendingPayment { Kind=kind,Race=u.Race.RaceType.ToString(),Key=u.Key,Paid=paid };
      }
      changed();
    }
    private FrameworkElement selectionRow(FeeKind kind,bool payment)
    {
      var catalog=payment?paymentUnits(kind):units(kind,false);
      var rules=_settings.Sections.Rules(Scope,kind).Copy();
      var wrap=new WrapPanel { Margin=new Thickness(0,1,0,1),Orientation=Orientation.Horizontal };
      var title=label(payment?"Bereits erhalten:":"Befreiung:");title.Width=98;title.Margin=new Thickness(0,3,2,3);wrap.Children.Add(title);
      var choices=new List<Choice>();
      var captions=new List<Action>();
      var received=payment?catalog.ToDictionary(u=>u,u=>existingPayment(kind,u)):null;
      void sync()
      {
        _synchronizing=true;
        try
        {
          // Each athlete/charge is evaluated once per action, then its result is
          // reused in the club, federation, team and individual selections.
          var states=new Dictionary<FeeUnit,UnitState>();
          foreach(var u in catalog)
          {
            decimal amount=payment?received[u]:0m;
            bool? selected;
            if (!payment) selected=rules.Matches(u);
            else if (u.Race!=null&&_pending.TryGetValue(pendingId(kind,u),out var pending))
            {
              amount=pending.Paid?u.Due:0m;selected=pending.Paid&&u.Due>0m;
            }
            else selected=amount<=0m?false:u.Due>0m&&amount>=u.Due?(bool?)true:null;
            states[u]=new UnitState { Enabled=!payment||u.Due>0m,Selected=selected,Received=amount };
          }
          foreach(var c in choices)
          {
            int enabled=0, selected=0, unselected=0;
            decimal paid=0m,due=0m;
            foreach(var u in c.Units)
            {
              var st=states[u];
              if(st.Enabled)
              {
                enabled++;
                if(st.Selected==true)selected++;
                else if(st.Selected==false)unselected++;
              }
              paid+=st.Received;due+=u.Due;
            }
            c.Enabled=enabled>0;
            c.State=enabled==0?(paid>0m?(bool?)null:false):unselected==enabled?(bool?)false:selected==enabled?(bool?)true:null;
            c.ToolTip=selected+" von "+enabled+" wählbaren Einträgen vollständig ausgewählt"+
              (payment?" – erhalten: "+EntryFeeCalculation.Money(paid)+", fällig: "+EntryFeeCalculation.Money(due):"");
            if(payment && !c.Enabled && paid>0m)
              c.ToolTip+=" – keine offene Forderung; gespeicherter Zahlbetrag bleibt erhalten.";
            c.VirtualRow?.Update(c.Enabled,c.State,c.ToolTip);
            if(c.Check!=null)
            {
              if(c.Check.IsChecked!=c.State)c.Check.IsChecked=c.State;
              if(c.Check.IsEnabled!=c.Enabled)c.Check.IsEnabled=c.Enabled;
              if(!Equals(c.Check.ToolTip,c.ToolTip))c.Check.ToolTip=c.ToolTip;
            }
          }
          foreach(var updateCaption in captions) updateCaption();
        }
        finally{_synchronizing=false;}
      }
      void apply(IEnumerable<Choice> selected,bool value)
      {
        if(_synchronizing)return;
        foreach(var c in selected.Where(c=>c.Enabled))c.Apply(value);
        if(!payment)_settings.Sections.SetRules(Scope,kind,rules);
        changed();sync();
        if(!payment)
        {
          // Rebuild only the lightweight dependent payment selection; the
          // expensive popup controls are created only when the user opens it.
          _paymentCatalog.Remove(kind);
          _paymentRows[kind].Content=selectionRow(kind,true);
        }
        updateReview();
      }
      string caption(int type,string id)
      {
        var names=type==0?_clubNames:type==1?_nationNames:_teamNames;
        return names.TryGetValue(id,out var name)?name:id;
      }
      IEnumerable<string> groupKeys(FeeUnit u,int t)=>t==0?u.Clubs:t==1?u.Nations:u.Teams;
      bool fixedDeposit=kind==FeeKind.Deposit&&_draft.DepositMode!=DepositMode.PerBib;
      void addDropdown(string name,List<Choice> items)
      {
        choices.AddRange(items);
        string summary()
        {
          int n=items.Count(c=>c.Enabled&&c.State==true), partial=items.Count(c=>c.Enabled&&c.State==null);
          return name+(n+partial>0?" ("+n+(partial>0?" + "+partial+" teilw.":"")+")":"");
        }
        if(name=="Teilnehmer")
        {
          var rows=items.Select(c=>c.VirtualRow=new FeeVirtualRow { Caption=c.Caption, Apply=v=>apply(new[]{c},v) }).ToList();
          var virtualDrop=new FeeVirtualDropdown(name,rows,v=>apply(items,v)) { Width=119,Margin=new Thickness(2,3,2,3),IsEnabled=items.Count>0 };
          captions.Add(()=>{var captionText=summary();virtualDrop.SetCaption(captionText);virtualDrop.ToolTip=captionText;});
          wrap.Children.Add(virtualDrop);
          return;
        }
        var drop=new FeeCheckDropdown(name){Width=119,Margin=new Thickness(2,3,2,3),Tag=name,IsEnabled=items.Count>0};
        captions.Add(()=>{var captionText=summary();drop.SetCaption(captionText);drop.ToolTip=captionText;});wrap.Children.Add(drop);
        bool built=false;
        drop.DropDownOpened+=(sender,args)=>{
          if(built)return;
          built=true;
          foreach(var c in items)
          {
            c.Check=drop.AddOption(c.Caption,c.State);
            c.Check.IsEnabled=c.Enabled;c.Check.ToolTip=c.ToolTip;ToolTipService.SetShowOnDisabled(c.Check,true);
            var current=c;
            c.Check.Checked+=(s,e)=>apply(new[]{current},true);
            c.Check.Unchecked+=(s,e)=>apply(new[]{current},false);
          }
          drop.AddBulkSelection(v=>apply(items,v));drop.AddSearch(true);
        };
      }
      for(int type=0;type<3;type++)
      {
        if(fixedDeposit&&(_draft.DepositMode==DepositMode.Fixed?type!=0:type!=1))continue;
        int t=type;
        var items=catalog.SelectMany(u=>groupKeys(u,t).Select(id=>new{Id=id,Unit=u})).GroupBy(x=>x.Id)
          .OrderBy(g=>caption(t,g.Key)).Select(g=>{
            string id=g.Key;var members=g.Select(x=>x.Unit).ToList();
            return new Choice{Caption=caption(t,id),Units=members,Apply=v=>{
              if(payment)stage(kind,members,v);else rules.SetGroup(t,id,members,v);
            }};
          }).ToList();
        addDropdown(type==0?"Vereine":type==1?"Verbände":"Mannschaften",items);
      }
      if(kind!=FeeKind.Team&&!fixedDeposit)
      {
        var items=catalog.GroupBy(u=>u.Key).OrderBy(g=>g.First().Caption).Select(g=>{
          var members=g.ToList();
          return new Choice{Caption=_race==null?(g.First().ShortCaption??g.First().Caption):g.First().Caption,Units=members,Apply=v=>{
            if(payment)stage(kind,members,v);else foreach(var u in members)rules.SetUnit(u,v);
          }};
        }).ToList();
        addDropdown("Teilnehmer",items);
      }
      sync();return wrap;
    }
    private List<string> reviewChanges()
    {
      var changes=Races.Where(r=>_reviewRowsAtLoad.ContainsKey(r.RaceType.ToString()))
        .SelectMany(r=>_settings.Sections.Changes(r,_settings,_reviewRowsAtLoad[r.RaceType.ToString()]).Select(c=>r.RaceType+": "+c)).ToList();
      if(rosterChangedSinceLoad())
        changes.Insert(0,"Die Meldeliste wurde während der Bearbeitung geändert. Bitte Konfiguration zurücksetzen und neu prüfen.");
      if(_settings.PaymentMigrationPending)
        changes.Insert(0,"Alte Zahlvermerke ohne ursprüngliche Beträge: bitte anhand der tatsächlichen Zahlungen prüfen.");
      return changes;
    }
    private List<string> invalidPendingIds()
    {
      var invalid=new List<string>();
      foreach(var group in _pending.Values.Where(p=>p.Paid).GroupBy(p=>p.Kind))
      {
        var valid=new HashSet<string>(paymentUnits(group.Key).Where(u=>u.Race!=null&&u.Due>0m).Select(u=>pendingId(group.Key,u)));
        invalid.AddRange(group.Select(p=>pendingId(p.Kind,p.Race,p.Key)).Where(id=>!valid.Contains(id)));
      }
      return invalid;
    }
    private void updateReview()
    {
      if (_reviewButton==null) return;
      if (_cancelPending!=null)
        _cancelPending.Visibility=invalidPendingIds().Count>0?Visibility.Visible:Visibility.Collapsed;
      // Only changes to the previously saved roster trigger review. Editing
      // tariffs, exemptions and payment marks leaves those findings unchanged.
      var changes=_cachedReview??(_cachedReview=reviewChanges());
      _reviewButton.IsEnabled=!_reviewed && changes.Count>0;
      _reviewHint.Text=_reviewed?"Prüfung wird beim Speichern übernommen.":changes.Count==0?"":changes.Count+" abrechnungsrelevante Änderungen – bitte prüfen.";
      _reviewHint.Foreground=changes.Count>0 && !_reviewed?System.Windows.Media.Brushes.DarkOrange:System.Windows.Media.Brushes.Black;
    }
    private void review()
    {
      if(rosterChangedSinceLoad())
      {
        MessageBox.Show("Die Meldeliste wurde während der Bearbeitung geändert. Bitte die Konfiguration zurücksetzen und neu prüfen.","Nenngelder");
        return;
      }
      var changes=_cachedReview=reviewChanges();
      if (changes.Count==0) return;
      var stack=new StackPanel { Margin=new Thickness(12) };
      stack.Children.Add(new TextBlock { Text="Abrechnungsrelevante Änderungen seit der letzten Prüfung. Es werden keine Zahlungen automatisch bestätigt.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,8) });
      var rowText=new FrameworkElementFactory(typeof(TextBlock));
      rowText.SetBinding(TextBlock.TextProperty,new Binding());
      rowText.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);
      rowText.SetValue(FrameworkElement.MarginProperty,new Thickness(0,0,0,5));
      var list=new ItemsControl { ItemsSource=changes,ItemTemplate=new DataTemplate { VisualTree=rowText } };
      stack.Children.Add(new ScrollViewer { Content=list,MaxHeight=350,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled });
      var button=new Button { Content="Als überprüft markieren",HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,10,0,0),Padding=new Thickness(8,3,8,3) };
      stack.Children.Add(button);
      var dialog=new Window { Title="Meldeliste überprüfen",Content=stack,Width=650,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner };
      var owner=Window.GetWindow(this); if (owner!=null) dialog.Owner=owner;
      button.Click+=(s,e)=>{dialog.DialogResult=true;};
      if (dialog.ShowDialog()==true) { _reviewed=true;_dirty=true;updateReview(); }
    }

    private void refreshRateDefaults()
    {
      if (_loading || !decimal.TryParse(_defaultAmount.Text, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, _culture, out var amount) || amount < 0 || amount > 999999m || decimal.Round(amount, 2) != amount) return;
      foreach (var pair in _fields)
        foreach (var field in pair.Value)
          if (decimal.TryParse(field.Value.Text, NumberStyles.Number, _culture, out var value) && value == _draft.DefaultAmount)
            field.Value.Text = amount.ToString("F2", _culture);
      // Legacy native data may contain explicit entries equal to the old default.
      // They are inherited values, not deviations from the default.
      foreach (var values in new[] { _draft.Classes, _draft.GroupRates, _draft.CategoryRates })
        foreach (var key in values.Where(p => p.Value == _draft.DefaultAmount).Select(p => p.Key).ToList())
          values.Remove(key);
      _draft.DefaultAmount = amount;
    }
    private void showRates()
    {
      bool enabled = _individual.IsChecked == true;
      _individualMode.IsEnabled = enabled;
      var mode = (IndividualFeeMode)_individualMode.SelectedIndex;
      _defaultAmount.IsEnabled = enabled && mode == IndividualFeeMode.Flat;
      if (!enabled || mode == IndividualFeeMode.Flat) { _rateContent.Content = null; return; }
      if (!_tables.TryGetValue(mode, out var element))
      {
        IEnumerable<KeyValuePair<string, string>> entries;
        Dictionary<string, decimal> values;
        if (mode == IndividualFeeMode.Class)
        {
          entries = _dm.GetParticipantClasses().OrderBy(c => c.SortPos).Select(c => new KeyValuePair<string, string>(c.Id, c.Name));
          values = _draft.Classes;
        }
        else if (mode == IndividualFeeMode.Group)
        {
          entries = _dm.GetParticipantGroups().OrderBy(c => c.SortPos).Select(c => new KeyValuePair<string, string>(c.Id, c.Name));
          values = _draft.GroupRates;
        }
        else
        {
          entries = _dm.GetParticipantCategories().OrderBy(c => c.SortPos).Select(c => new KeyValuePair<string, string>(c.Name.ToString(), c.PrettyName));
          values = _draft.CategoryRates;
        }
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var list = new List<KeyValuePair<string, TextBox>>();
        foreach (var entry in entries)
        {
          var name = label(entry.Value);
          decimal seed = _draft.DefaultAmount;
          if (decimal.TryParse(_defaultAmount.Text, NumberStyles.Number, _culture, out var current)) seed = current;
          var input = money(values.TryGetValue(entry.Key, out var v) ? v : seed);
          int index = grid.RowDefinitions.Count;
          grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
          Grid.SetRow(name, index); Grid.SetRow(input, index); Grid.SetColumn(input, 1);
          grid.Children.Add(name); grid.Children.Add(input); list.Add(new KeyValuePair<string, TextBox>(entry.Key, input));
        }
        var panel = new StackPanel();
        panel.Children.Add(label("Abweichende Beträge können einzeln geändert werden."));
        panel.Children.Add(new ScrollViewer { MaxHeight = 200, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, Content = grid });
        _fields[mode] = list;
        _tables[mode] = element = panel;
      }
      _rateContent.Content = element;
    }
    private decimal parse(TextBox input)
    {
      if (!decimal.TryParse(input.Text, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, _culture, out decimal amount) ||
        amount < 0 || amount > 999999m || decimal.Round(amount, 2) != amount)
        throw new FormatException("Bitte einen gültigen Eurobetrag von 0 bis 999.999,00 mit höchstens zwei Nachkommastellen eingeben.");
      return amount;
    }
    private void applyTariffs()
    {
      var edited=_draft.Copy();
      edited.IndividualEnabled=_individual.IsChecked==true;
      if (edited.IndividualEnabled)
      {
        edited.DefaultAmount=parse(_defaultAmount);
        edited.IndividualMode=(IndividualFeeMode)_individualMode.SelectedIndex;
        foreach (var pair in _fields)
        {
          var values=pair.Key==IndividualFeeMode.Class?edited.Classes:pair.Key==IndividualFeeMode.Group?edited.GroupRates:edited.CategoryRates;
          foreach (var field in pair.Value)
          {
            values.Remove(field.Key);
            if (!string.IsNullOrWhiteSpace(field.Value.Text))
            {
              var value=parse(field.Value); if(value!=edited.DefaultAmount) values[field.Key]=value;
            }
          }
        }
      }
      edited.TeamEnabled=_team.IsChecked==true;
      if (edited.TeamEnabled)
      {
        edited.TeamRates[EntryFeeSettings.DefaultScoringId]=parse(_teamAmount);
        if (_teamRateChanged) edited.TeamOverrides.Remove(EntryFeeSettings.DefaultScoringId);
      }
      edited.DepositMode=_deposit.IsChecked!=true?DepositMode.None:
        _depositMode.SelectedIndex==0?DepositMode.PerBib:_depositMode.SelectedIndex==1?DepositMode.Fixed:DepositMode.FixedNation;
      if (edited.DepositMode!=DepositMode.None) edited.DepositAmount=parse(_depositAmount);
      foreach (var kind in FeeSections.Kinds) _settings.Sections.SetTariff(_settings,Scope,kind,edited);
      _draft=edited;
    }
    public void SaveChanges()
    {
      if (_draft==null) return;
      if (!_dirty)
      {
        if (_migrationPending || _settings.PaymentMigrationPending || (_race==null && _settings.NeedsNativeProjection(_dm)))
        {
          if (_dm.GetDB().GetKeyValue(EntryFeeSettings.StorageKey)!=_loadedConfig)
            throw new InvalidOperationException("Die Nenngeldkonfiguration wurde zwischenzeitlich geändert. Bitte neu öffnen.");
          var now=roster();
          if (now.Count!=_loadedRoster.Count||now.Any(p=>!_loadedRoster.TryGetValue(p.Key,out var value)||value!=p.Value))
            throw new InvalidOperationException("Die Meldeliste wurde geändert. Bitte die Konfiguration neu öffnen.");
          _settings.Save(_dm);reload();
        }
        return;
      }
      var current=roster();
      if (current.Count!=_loadedRoster.Count||current.Any(p=>!_loadedRoster.TryGetValue(p.Key,out var value)||value!=p.Value))
        throw new InvalidOperationException("Die Meldeliste wurde während der Bearbeitung geändert. Bitte Nenngeldkonfiguration zurücksetzen und neu prüfen.");
      if (_dm.GetDB().GetKeyValue(EntryFeeSettings.StorageKey)!=_loadedConfig)
        throw new InvalidOperationException("Die Nenngeldkonfiguration wurde zwischenzeitlich geändert. Bitte zurücksetzen und neu bearbeiten.");
      applyTariffs();
      var operations=new List<Action>();
      foreach (var r in Races)
      {
        var key=r.RaceType.ToString(); var fees=_settings.ForRace(r.RaceType);
        foreach (var kind in FeeSections.Kinds)
        {
          var pending=_pending.Values.Where(p=>p.Race==key&&p.Kind==kind).ToList();
          if (pending.Count==0) continue;
          var catalog=FeeSections.Units(r,_settings,fees,kind,true).ToDictionary(u=>u.Key);
          var edits=new List<KeyValuePair<string,decimal?>>();
          foreach (var p in pending)
          {
            if (p.Paid && ((!catalog.TryGetValue(p.Key,out var u)||u.Due<=0m) ||
              (_race==null && kind==FeeKind.Deposit && fees.DepositMode!=_draft.DepositMode)))
              throw new InvalidOperationException("Eine markierte Zahlung ist nicht mehr zuordenbar. Bitte die Auswahl oder den Tarif korrigieren.");
            decimal due=catalog.TryGetValue(p.Key,out var currentUnit)?currentUnit.Due:0m;
            edits.Add(new KeyValuePair<string,decimal?>(p.Key,p.Paid?(decimal?)due:null));
          }
          operations.Add(()=>_settings.Sections.SetReceipts(key,kind,edits,_race==null));
        }
      }
      // Explicit fee edits become the new calculation baseline. Outstanding
      // external roster findings survive until actually confirmed.
      foreach(var operation in operations) operation();
      foreach(var r in Races)
        _settings.Sections.RebaseReview(r,_settings,_reviewRowsAtLoad[r.RaceType.ToString()],_reviewed);
      _settings.Save(_dm);_dirty=false;reload();
    }
  }
}
