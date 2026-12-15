using System.IO;
using System.Windows;
namespace TileGarden;
public partial class App:Application
{
    System.Threading.Mutex? mutex;
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if(e.Args.Length==2&&e.Args[0]=="--self-test"){try{File.WriteAllText(e.Args[1],SelfTests.Run());Shutdown(0);}catch(Exception ex){File.WriteAllText(e.Args[1],ex.ToString());Shutdown(1);}return;}
        mutex=new System.Threading.Mutex(true,"Local\\GC.TileGarden.v1",out bool fresh);if(!fresh){Ui.Confirm(null,"叠翠麻将已经打开","请切换到现有窗口。",false);Shutdown();return;}
        var window=new MainWindow();MainWindow=window;window.Show();
    }
    protected override void OnExit(ExitEventArgs e){mutex?.Dispose();base.OnExit(e);}
}
