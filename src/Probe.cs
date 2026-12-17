using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Net.Http;
using System.Net.Sockets;
using System.Linq;
namespace ZapretDesktop {
static class Probe {
 public static readonly string[] Names={"YouTube","Discord","Telegram"};
 static readonly string[] urls={"https://www.youtube.com/generate_204","https://discord.com/api/v10/gateway","https://telegram.org/"};
 public static async Task<int> Test(int i,CancellationToken cancel){
  try{
   using(var h=new HttpClientHandler{UseProxy=false,UseCookies=false,AllowAutoRedirect=false})
   using(var c=new HttpClient(h)){
    c.Timeout=TimeSpan.FromSeconds(4);c.DefaultRequestHeaders.ConnectionClose=true;
    var watch=Stopwatch.StartNew();
    using(var response=await c.GetAsync(urls[i],HttpCompletionOption.ResponseHeadersRead,cancel)){
     if((int)response.StatusCode!=(i==0?204:200))return -1;
     return (int)watch.ElapsedMilliseconds;
    }
   }
  }catch{return -1;}
 }
 public static Task<int[]> All(CancellationToken cancel){return Task.WhenAll(Enumerable.Range(0,3).Select(i=>Test(i,cancel)));}
 public static async Task<int> Tcp(string host,int port){
  try{using(var tcp=new TcpClient(AddressFamily.InterNetwork)){
   var t=Stopwatch.StartNew();var task=tcp.ConnectAsync(host,port);
   if(await Task.WhenAny(task,Task.Delay(3000))!=task)return -1;
   await task;return (int)t.ElapsedMilliseconds;
  }}catch{return -1;}
 }
}
}
