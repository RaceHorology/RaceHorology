using RaceHorologyLib;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace RaceHorology
{
  /// <summary>
  /// Interaction logic for StdProgressDlg.xaml
  /// </summary>
  public partial class StdProgressDlg : Window
  {
    public StdProgressDlg()
    {
      InitializeComponent();
    }

    CancellationTokenSource _cancellation;
    bool _finished;
    bool _closed;

    /// <summary>
    /// Shows the dialog and closes it once the progress reports Finished.
    /// If a cancellation is passed, the dialog offers to cancel the operation (also by closing the window).
    /// </summary>
    public void ShowAndClose(Progress<StdProgress> progress, CancellationTokenSource cancellation = null)
    {
      progressUC.Init(progress);

      progress.ProgressChanged += Progress_ProgressChanged;

      _cancellation = cancellation;
      btnCancel.Visibility = cancellation != null ? Visibility.Visible : Visibility.Collapsed;

      Show();
    }

    private void Progress_ProgressChanged(object sender, StdProgress e)
    {
      if (e.Finished && !_finished)
      {
        _finished = true;
        if (!_closed)
          Close();
      }
    }

    private void cancel()
    {
      if (_cancellation == null || _cancellation.IsCancellationRequested)
        return;

      _cancellation.Cancel();
      btnCancel.IsEnabled = false;
      progressUC.lblStatus.Content = "Wird abgebrochen ...";
    }

    private void btnCancel_Click(object sender, RoutedEventArgs e)
    {
      cancel();
    }

    private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
      _closed = true;
      if (!_finished)
        cancel();
    }
  }
}
