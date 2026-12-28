using RaceHorologyLib;
using System;
using System.Windows.Controls;

namespace RaceHorology
{
  /// <summary>
  /// Interaction logic for TeamResultsPrintUC.xaml
  /// </summary>
  public partial class TeamResultsPrintUC : UserControl, IReportSubUC
  {
    public TeamResultsPrintUC()
    {
      InitializeComponent();
    }

    public void HandleReportGenerator(IPDFReport reportGenerator)
    {
      if (reportGenerator is TeamRaceResultReport teamReport)
      {
        chkPrintNonConsideredTeamParticipants.IsChecked = teamReport.PrintNonConsideredTeamParticipants;
        cbWithRaceHeader.IsChecked = teamReport.WithRaceHeader;
      }
    }
    public void Apply(IPDFReport reportGenerator)
    {
      var teamReport = reportGenerator as TeamRaceResultReport;
      if (teamReport != null)
      {
        try
        {
          teamReport.PrintNonConsideredTeamParticipants = chkPrintNonConsideredTeamParticipants.IsChecked == true;
          teamReport.WithRaceHeader = cbWithRaceHeader.IsChecked == true;
        }
        catch (Exception)
        {
        }
      }
    }
  }
}
