using System;
using System.IO;
using System.IO.Pipes;
using System.Diagnostics;
using System.Security.Principal;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
namespace ZapretDesktop {
// A single connection lives as long as the owned engine. No command line is accepted over IPC.
sealed class Session:IDisposable {
 NamedPipeServerStream pipe;
 Process helper;
 StreamReader reader;StreamWriter writer;
 public int Pid;
 [DllImport("kernel32.dll")] static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe,out int pid);
 [DllImport("kernel32.dll")] static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe,out int pid);
 public async Task Connect(string version,bool game){
  var token="ZapretDesktop-"+Guid.NewGuid().ToString("N");
  pipe=new NamedPipeServerStream(token,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous);
  var wait=Task.Factory.FromAsync(pipe.BeginWaitForConnection,pipe.EndWaitForConnection,null);
  var command=new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName,
      "--worker "+token+" "+version+" "+(game?"1":"0")){UseShellExecute=true,Verb="runas"};
  helper=await Task.Run(()=>Process.Start(command));
  for(int n=0;!wait.IsCompleted&&n<150&&!helper.HasExited;n++)await Task.Delay(100);
  if(!wait.IsCompleted)throw new IOException("Служебное окно не ответило");
  await wait;
  int pid;
  if(!GetNamedPipeClientProcessId(pipe.SafePipeHandle,out pid)||pid!=helper.Id)throw new IOException("Неверный процесс");
  reader=new StreamReader(pipe);writer=new StreamWriter(pipe){AutoFlush=true};
  if(await Read()!="READY")throw new IOException("Движок не готов");
 }
 async Task<string> Read(){
  var read=reader.ReadLineAsync();
  if(await Task.WhenAny(read,Task.Delay(30000))!=read)throw new TimeoutException("Истекло время запуска");
  var line=await read;
  if(line==null)throw new IOException("Движок завершился");
  if(line.StartsWith("ERR "))throw new IOException(line.Substring(4));
  return line;
 }
 public async Task Start(int index){
  Pid=0;await writer.WriteLineAsync(index.ToString());Pid=int.Parse(await Read());
 }
 public bool Running(){
  try{return Pid>0&&!helper.HasExited&&Array.Exists(Process.GetProcessesByName("winws2"),p=>p.Id==Pid);}catch{return false;}
 }
 public void Dispose(){
  try{if(pipe!=null)pipe.Dispose();}catch{}
  try{if(helper!=null){helper.WaitForExit(3200);helper.Dispose();}}catch{}Pid=0;
 }
 static void Stop(Process child){
  if(child==null)return;
  try{if(!child.HasExited){child.Kill();child.WaitForExit(3000);}}finally{child.Dispose();}
 }
 public static int Worker(string[] args){
  if(args.Length!=4||!System.Text.RegularExpressions.Regex.IsMatch(args[1],"^ZapretDesktop-[a-f0-9]{32}$"))return 2;
  using(var client=new NamedPipeClientStream(".",args[1],PipeDirection.InOut,PipeOptions.None,TokenImpersonationLevel.Identification)){
   client.Connect(10000);int parent;
   if(!GetNamedPipeServerProcessId(client.SafePipeHandle,out parent)||
      !String.Equals(Process.GetProcessById(parent).MainModule.FileName,Process.GetCurrentProcess().MainModule.FileName,StringComparison.OrdinalIgnoreCase))return 2;
   using(var output=new StreamWriter(client){AutoFlush=true}){
    var input=new StreamReader(client);Process child=null;
    try{
     var folder=Engine.Dir(args[2]);Engine.Validate(folder,args[2]);var files=Engine.Profiles(folder);
     var bin=Path.Combine(folder,"bin");output.WriteLine("READY");
     string line;
     while((line=input.ReadLine())!=null){
      int n;if(!int.TryParse(line,out n)||n<0||n>=files.Length)break;
      Stop(child);child=null;
      if(Engine.Foreign())throw new IOException("Уже работает другая копия Zapret. Остановите её вручную.");
      var psi=new ProcessStartInfo(Path.Combine(bin,"winws2.exe"),Engine.Args(folder,files[n],args[3]=="1")){
       UseShellExecute=false,WorkingDirectory=bin,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true
      };
      string last="";
      child=new Process{StartInfo=psi};
      DataReceivedEventHandler save=(s,e)=>{if(!String.IsNullOrEmpty(e.Data))last=e.Data.Substring(0,Math.Min(170,e.Data.Length));};
      child.OutputDataReceived+=save;child.ErrorDataReceived+=save;
      child.Start();child.BeginOutputReadLine();child.BeginErrorReadLine();
      if(child.WaitForExit(850))throw new IOException("Flowseal завершился ("+child.ExitCode+"). "+last);
      output.WriteLine(child.Id);
     }
    }catch(Exception e){try{output.WriteLine("ERR "+e.Message.Replace("\r"," ").Replace("\n"," "));}catch{}return 1;}
    finally{Stop(child);}
   }
  }return 0;
 }
}
}
