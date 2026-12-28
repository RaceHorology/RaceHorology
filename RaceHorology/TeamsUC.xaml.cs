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

using GongSolutions.Wpf.DragDrop;
using RaceHorologyLib;
using System;
using System.IO;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;

namespace RaceHorology
{
  /// <summary>
  /// Interaction logic for ClassesAndGroupsUC.xaml
  /// </summary>
  public partial class TeamsUC : UserControl
  {
    AppDataModel _dm;
    TeamsEditViewModel _cgVM;
    private int _editSlot = 1;
    private bool _changingSlot;

    public event EventHandler ClubTeamsAssigned;

    public TeamsUC()
    {
      InitializeComponent();
      IsVisibleChanged += TeamsUC_IsVisibleChanged;
      cmbAssignmentSlot.SelectionChanged += onEditSlotChanged;
      cmbAssignmentRace.SelectionChanged += (sender, e) => updateAssignmentLabels();
    }

    public void Init(AppDataModel dm)
    {
      _dm = dm;
      cmbAssignmentRace.ItemsSource = _dm.GetRaces();
      cmbAssignmentRace.SelectedIndex = 0;

      ucSaveOrReset.Init("Team- und Teamänderungen", null, null, changed, save, reset);
    }


    private void TeamsUC_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
      if (!(bool)e.OldValue && (bool)e.NewValue)
      {
        // Become visible
        updateAssignmentLabels();
        connectDataGrids();
      }
      else if ((bool)e.OldValue && !(bool)e.NewValue)
      {
        // Become invisible
        if (_cgVM != null && !_cgVM.DifferentToDataModel())
        {
          _cgVM = null;
        }
      }
    }


    protected void connectDataGrids()
    {
      if (_cgVM == null)
      {
        _cgVM = new TeamsEditViewModel(_dm, _editSlot);
        DataContext = _cgVM;
      }
    }

    private void updateAssignmentLabels()
    {
      var race = cmbAssignmentRace.SelectedItem as Race;
      for (int i = 0; i < cmbAssignmentSlot.Items.Count; i++)
        if (cmbAssignmentSlot.Items[i] is ComboBoxItem item)
          item.Content = race?.RaceConfiguration.GetTeamStandingLabel(i + 1) ?? "Wertung " + (i + 1);
    }

    private void onEditSlotChanged(object sender, SelectionChangedEventArgs e)
    {
      if (_dm == null || _changingSlot || cmbAssignmentSlot.SelectedIndex < 0) return;
      int next = cmbAssignmentSlot.SelectedIndex + 1;
      if (next == _editSlot) return;
      if (_cgVM != null && (!dgTeams.CommitEdit(DataGridEditingUnit.Cell, true) ||
        !dgTeams.CommitEdit(DataGridEditingUnit.Row, true) || !dgGroups.CommitEdit(DataGridEditingUnit.Cell, true) ||
        !dgGroups.CommitEdit(DataGridEditingUnit.Row, true) || changed()))
      {
        MessageBox.Show("Bitte zuerst die Änderungen der aktuellen Wertung speichern oder zurücksetzen.");
        _changingSlot = true;
        cmbAssignmentSlot.SelectedIndex = _editSlot - 1;
        _changingSlot = false;
        return;
      }
      _editSlot = next;
      _cgVM = null;
      connectDataGrids();
    }

    private void btnAssignClubTeams_Click(object sender, RoutedEventArgs e)
    {
      if (_dm == null)
        return;

      connectDataGrids();

      // Do not mix the immediate import with uncommitted changes in the edit grids.
      if (!dgTeams.CommitEdit(DataGridEditingUnit.Cell, true)
          || !dgTeams.CommitEdit(DataGridEditingUnit.Row, true)
          || !dgGroups.CommitEdit(DataGridEditingUnit.Cell, true)
          || !dgGroups.CommitEdit(DataGridEditingUnit.Row, true)
          || changed())
      {
        MessageBox.Show("Bitte zuerst die Änderungen an Teams und Team-Gruppen speichern oder zurücksetzen.",
          "Automatische Mannschaften", MessageBoxButton.OK, MessageBoxImage.Information);
        return;
      }

      var race = cmbAssignmentRace.SelectedItem as Race;
      int slot = cmbAssignmentSlot.SelectedIndex + 1;
      var config = race?.RaceConfiguration.GetTeamRaceResultConfig(slot);
      if (config == null)
      {
        MessageBox.Show("Bitte ein Rennen und eine darin aktivierte Mannschaftswertung auswählen.");
        return;
      }
      var source = sender == btnAssignNationTeams ? TeamAssignmentSource.Nation :
        sender == btnAssignFamilyTeams ? TeamAssignmentSource.Surname : TeamAssignmentSource.Club;
      string field = source == TeamAssignmentSource.Nation ? "Verband/Nation" :
        source == TeamAssignmentSource.Surname ? "Nachname" : "Verein";
      bool overwrite = chkOverwriteClubTeams.IsChecked == true;
      string mode = overwrite
        ? "Bestehende abweichende Mannschaftszuordnungen werden überschrieben."
        : "Bestehende Mannschaftszuordnungen bleiben erhalten.";

      if (MessageBox.Show($"Rennen: {race} · Wertung {slot}: {config.DisplayTitle}\n"
          + $"Mannschaften nach {field} aus gemeldeten Startern (mindestens {config.Minimum} zuweisbare Starter).\n\n"
          + mode + "\nTeilnehmer ohne Angabe bleiben unverändert.\n\n"
          + "Die Änderungen werden direkt gespeichert. Fortfahren?",
          "Automatische Mannschaften", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No)
          != MessageBoxResult.Yes)
        return;

      var result = ClubTeamAssignment.Apply(_dm, overwrite, source, race, slot, config.Minimum);
      reset();
      chkOverwriteClubTeams.IsChecked = false;
      if (result.AssignedParticipants + result.ReassignedParticipants > 0)
        ClubTeamsAssigned?.Invoke(this, EventArgs.Empty);

      string summary = $"Neue Mannschaften: {result.CreatedTeams}\n"
        + $"Neu zugewiesene Teilnehmer: {result.AssignedParticipants}\n"
        + $"Umgewiesene Teilnehmer: {result.ReassignedParticipants}\n"
        + $"Bereits richtig zugeordnet: {result.AlreadyAssigned}\n"
        + $"Bestehende Zuordnungen beibehalten: {result.KeptAssignments}\n"
        + $"Teilnehmer ohne Angabe: {result.WithoutClub}\n"
        + $"Gruppen unter Mindestgröße: {result.SmallTeams} ({result.SmallTeamParticipants} Starter)";

      if (result.AmbiguousClubs.Count > 0)
        summary += $"\n\nKeine Änderung für {result.AmbiguousParticipants} Teilnehmer, "
          + "da mehrere gleichnamige Mannschaften vorhanden sind:\n"
          + string.Join(", ", result.AmbiguousClubs);

      MessageBox.Show(summary, "Automatische Mannschaften", MessageBoxButton.OK,
        result.AmbiguousClubs.Count == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
    }


    private void btnImportTeams_Click(object sender, RoutedEventArgs e)
    {
      if (_dm == null) return;
      connectDataGrids();
      if (!dgTeams.CommitEdit(DataGridEditingUnit.Cell, true) ||
          !dgTeams.CommitEdit(DataGridEditingUnit.Row, true) ||
          !dgGroups.CommitEdit(DataGridEditingUnit.Cell, true) ||
          !dgGroups.CommitEdit(DataGridEditingUnit.Row, true) || changed())
      {
        MessageBox.Show("Bitte zuerst Änderungen der Zielwertung speichern oder zurücksetzen.");
        return;
      }
      var file = new OpenFileDialog { Filter = "Bewerbsdateien (*.mdb)|*.mdb", CheckFileExists = true };
      if (file.ShowDialog() != true) return;
      if (StringComparer.OrdinalIgnoreCase.Equals(Path.GetFullPath(file.FileName), Path.GetFullPath(_dm.GetDB().GetDBPath())))
      {
        MessageBox.Show("Bitte eine andere Bewerbsdatei auswählen.");
        return;
      }

      string temp = Path.Combine(Path.GetTempPath(), "RH-Teamimport-" + Guid.NewGuid().ToString("N"));
      Database db = null;
      AppDataModel source = null;
      bool connected = false;
      bool applying = false;
      try
      {
        // Connect() can update an older schema. Only ever open a disposable copy.
        Directory.CreateDirectory(temp);
        string copy = Path.Combine(temp, "Quelle.mdb");
        File.Copy(file.FileName, copy);
        File.SetAttributes(copy, FileAttributes.Normal);
        db = new Database();
        db.Connect(copy);
        connected = true;
        source = new AppDataModel(db, syncDsvTeamFlag: false);

        var panel = new StackPanel { Margin = new Thickness(14) };
        panel.Children.Add(new TextBlock { Text = "Quellwertung auswählen:" });
        var slots = new ComboBox { Margin = new Thickness(0, 6, 0, 10), MinWidth = 210 };
        for (int i = 1; i <= 3; i++)
          slots.Items.Add($"Wertung {i} ({source.GetTeams(i).Count} Mannschaften, {source.GetTeamGroups(i).Count} Gruppen)");
        slots.SelectedIndex = 0;
        panel.Children.Add(slots);
        panel.Children.Add(new TextBlock { Text = $"Ziel: {((ComboBoxItem)cmbAssignmentSlot.SelectedItem).Content}", TextWrapping = TextWrapping.Wrap });
        var assign = new CheckBox { Content = "Eindeutig übereinstimmende Teilnehmer zuordnen", IsChecked = false, Margin = new Thickness(0, 10, 0, 5) };
        panel.Children.Add(assign);
        panel.Children.Add(new TextBlock { Text = "Bestehende Zuordnungen bleiben erhalten. Es werden keine Teilnehmer oder Rennergebnisse importiert. Änderungen werden sofort gespeichert.", TextWrapping = TextWrapping.Wrap });
        var buttons = new WrapPanel { Margin = new Thickness(0, 12, 0, 0), HorizontalAlignment = HorizontalAlignment.Right };
        var ok = new Button { Content = "Importieren", IsDefault = true, Padding = new Thickness(8, 3, 8, 3) };
        var cancel = new Button { Content = "Abbrechen", IsCancel = true, Margin = new Thickness(6, 0, 0, 0), Padding = new Thickness(8, 3, 8, 3) };
        buttons.Children.Add(ok); buttons.Children.Add(cancel); panel.Children.Add(buttons);
        var dialog = new Window { Title = "Mannschaften importieren", Owner = Window.GetWindow(this),
          WindowStartupLocation = WindowStartupLocation.CenterOwner, Width = 440, SizeToContent = SizeToContent.Height,
          ResizeMode = ResizeMode.NoResize, Content = panel };
        ok.Click += (s, args) => dialog.DialogResult = true;
        if (dialog.ShowDialog() != true) return;

        applying = true;
        var result = TeamRegistryImport.Apply(source, slots.SelectedIndex + 1, _dm, _editSlot, assign.IsChecked == true);
        reset();
        ClubTeamsAssigned?.Invoke(this, EventArgs.Empty);
        MessageBox.Show($"Neue Gruppen: {result.CreatedGroups}\nNeue Mannschaften: {result.CreatedTeams}\nWiederverwendete Mannschaften: {result.ReusedTeams}\nÜbersprungene Gruppen / Mannschaften: {result.SkippedGroups} / {result.SkippedTeams}\nNeue Zuordnungen: {result.AssignedParticipants}\nBestehende Zuordnungen erhalten: {result.KeptAssignments}\nNicht eindeutig zuweisbar / nicht vorhanden: {result.UnmatchedParticipants}",
          "Mannschaftsimport");
      }
      catch (Exception ex)
      {
        if (applying) { reset(); ClubTeamsAssigned?.Invoke(this, EventArgs.Empty); }
        MessageBox.Show("Import fehlgeschlagen: " + ex.Message +
          (applying ? "\nBereits übernommene Einträge können gespeichert sein. Bitte Zielwertung prüfen." : ""),
          "Mannschaftsimport", MessageBoxButton.OK, MessageBoxImage.Error);
      }
      finally
      {
        try { if (source != null) source.Close(); else if (connected) db.Close(); }
        catch (Exception ex) { MessageBox.Show("Temporäre Quelldatei konnte nicht geschlossen werden: " + ex.Message); }
        finally { try { if (Directory.Exists(temp)) Directory.Delete(temp, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
      }
    }

    private void reset()
    {
      _cgVM?.Reset();
    }

    private void save()
    {
      _cgVM?.Store();
      ClubTeamsAssigned?.Invoke(this, EventArgs.Empty);
    }

    private bool changed()
    {
      return _cgVM != null && _cgVM.DifferentToDataModel();
    }

  }



  public class TeamsEditViewModel : TeamsEditVM
  {

    public TeamViewModelDD TeamViewModelDD { get; }
    public TeamGroupViewModelDD TeamGroupViewModelDD { get; }

    public TeamsEditViewModel(AppDataModel dm, int slot = 1) : base(dm, slot)
    {
      TeamViewModelDD = new TeamViewModelDD(TeamViewModel);
      TeamGroupViewModelDD = new TeamGroupViewModelDD(TeamGroupViewModel);
    }
  }


  public class TeamGroupViewModelDD : IDropTarget
  {
    TeamGroupVM _viewModel;
    public TeamGroupViewModelDD(TeamGroupVM viewModel)
    {
      _viewModel = viewModel;
    }

    void IDropTarget.DragOver(IDropInfo dropInfo)
    {
      var source = dropInfo.Data as TeamGroup;
      var target = dropInfo.TargetItem as TeamGroup;
      if (source != null && target != null)
      {
        dropInfo.Effects = DragDropEffects.Move;
        dropInfo.DropTargetAdorner = DropTargetAdorners.Insert;
      }
    }

    void IDropTarget.Drop(IDropInfo dropInfo)
    {
      var source = dropInfo.Data as TeamGroup;
      var target = dropInfo.TargetItem as TeamGroup;
      if (source != null && target != null)
      {
        var iSource = _viewModel.Items.IndexOf(source);
        var iTarget = _viewModel.Items.IndexOf(target);

        if (iSource != iTarget)
          _viewModel.Items.Move(iSource, iTarget);
      }
    }
  }


  public class TeamViewModelDD : IDropTarget
  {
    TeamsVM _viewModel;
    public TeamViewModelDD(TeamsVM viewModel) : base()
    {
      _viewModel = viewModel;
    }

    void IDropTarget.DragOver(IDropInfo dropInfo)
    {
      var source = dropInfo.Data as Team;
      var target = dropInfo.TargetItem as Team;
      if (source != null && target != null)
      {
        dropInfo.Effects = DragDropEffects.Move;
        dropInfo.DropTargetAdorner = DropTargetAdorners.Insert;
      }
    }

    void IDropTarget.Drop(IDropInfo dropInfo)
    {
      var source = dropInfo.Data as Team;
      var target = dropInfo.TargetItem as Team;

      if (source != null && target != null)
      {
        var iSource = _viewModel.Items.IndexOf(source);
        var iTarget = _viewModel.Items.IndexOf(target);

        if (iSource != iTarget)
          _viewModel.Items.Move(iSource, iTarget);
      }
    }
  }
}
