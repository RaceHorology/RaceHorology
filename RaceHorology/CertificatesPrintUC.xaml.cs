using RaceHorologyLib;
using System;
using System.Windows.Controls;
using System.Windows;

namespace RaceHorology
{
  /// <summary>
  /// Interaction logic for CertificatesPrintUC.xaml
  /// </summary>
  public partial class CertificatesPrintUC : UserControl, IReportSubUC
  {
    public CertificatesPrintUC()
    {
      InitializeComponent();
    }

    public void HandleReportGenerator(IPDFReport reportGenerator)
    {
      if (reportGenerator is Certificates certificates)
      {
        txtNumberCertificatesPerGrouping.Text = certificates.MaxCertificatesPerGroup.ToString();
        SetTeamMode(certificates.TeamStandingSlot > 0);
      }
    }

    public void SetTeamMode(bool team)
    {
      lblCertificateCount.Content = team ? "Mannschaften bis Rang je Gruppe:" : "Anzahl Urkunden pro Gruppe:";
    }

    public void Apply(IPDFReport reportGenerator)
    {
      if (reportGenerator is Certificates certificates &&
          int.TryParse(txtNumberCertificatesPerGrouping.Text, out int limit) && limit >= 0)
        certificates.MaxCertificatesPerGroup = limit;
    }
  }
}
