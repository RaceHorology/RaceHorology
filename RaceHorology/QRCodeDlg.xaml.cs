using QRCoder;
using RaceHorologyLib;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace RaceHorology
{
  /// <summary>
  /// Interaction logic for QRCodeDlg.xaml
  /// </summary>
  public partial class QRCodeDlg : Window
  {
    DSVAlpin2HTTPServer _server;

    public QRCodeDlg(DSVAlpin2HTTPServer server)
    {
      _server = server;
      InitializeComponent();

      imgQRCode.Source = QRCodeUtils.GetUrlQR(server);
      txtUrl.Text = server.GetUrl();
    }

    private void onClickQRCode(object sender, MouseButtonEventArgs e)
    {
      System.Diagnostics.Process.Start(_server.GetUrl());
    }
  }


  public static class QRCodeUtils
  {
    static public BitmapImage GetUrlQR(DSVAlpin2HTTPServer alpinServer)
    {
      return alpinServer != null ? GetUrlQR(alpinServer.GetUrl()) : null;
    }

    static public BitmapImage GetUrlQR(string url)
    {
      if (!string.IsNullOrEmpty(url))
      {
        QRCodeGenerator qrGenerator = new QRCodeGenerator();
        QRCodeData qrCodeData = qrGenerator.CreateQrCode(url, QRCodeGenerator.ECCLevel.Q);
        QRCode qrCode = new QRCode(qrCodeData);
        System.Drawing.Bitmap bitmap = qrCode.GetGraphic(10);

        BitmapImage bitmapimage = new BitmapImage();
        using (System.IO.MemoryStream memory = new System.IO.MemoryStream())
        {
          bitmap.Save(memory, System.Drawing.Imaging.ImageFormat.Bmp);
          memory.Position = 0;
          bitmapimage.BeginInit();
          bitmapimage.StreamSource = memory;
          bitmapimage.CacheOption = BitmapCacheOption.OnLoad;
          bitmapimage.EndInit();
        }

        return bitmapimage;
      }
      return null;
    }

    /// <summary>
    /// Saves the QR code of the URL as PNG, e.g. for printing it on notices
    /// </summary>
    static public void SaveUrlQRAsPng(string url, string path)
    {
      QRCodeGenerator qrGenerator = new QRCodeGenerator();
      QRCodeData qrCodeData = qrGenerator.CreateQrCode(url, QRCodeGenerator.ECCLevel.Q);
      using (System.Drawing.Bitmap bitmap = new QRCode(qrCodeData).GetGraphic(20))
        bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
    }
  }
}
