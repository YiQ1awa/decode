using System;
using System.IO;
using System.Windows.Forms;
namespace WcyTea {
static class Program {
    [STAThread]
    static int Main(string[] args) {
        if(args.Length>0&&args[0]=="--self-test")return AllTests.Run(args.Length>1?args[1]:Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"self-test.log"));
        if(args.Length>0&&args[0]=="--task"){
            try{if(args.Length!=3)throw new ArgumentException("Usage: decode.exe --task task.json result.bin");
                var file=new FileInfo(args[1]);if(file.Length>10*1024*1024)throw new ArgumentException("Task file exceeds 10 MiB.");
                var task=TaskProfile.Import(File.ReadAllText(args[1],System.Text.Encoding.UTF8));
                File.WriteAllBytes(args[2],CryptoEngine.Run(task.ToJob()).Bytes);return 0;
            }catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}
        }
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException+=delegate(object s,System.Threading.ThreadExceptionEventArgs e){using(var d=new ErrorDialog(ErrorGuide.Explain("decode",e.Exception,"界面操作")))d.ShowDialog();};
        var form=new MainForm();if(args.Length==3&&args[0]=="--ui-test")form.Shown+=async delegate{await form.SmokeTest(args[1],args[2]);};Application.Run(form);return Environment.ExitCode;
    }
}
}
