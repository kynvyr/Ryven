global using Bloxstrap.Enums;
global using Bloxstrap.Models.APIs.Roblox;
global using System.Globalization;
global using System.Text;
global using System.Text.Json;
global using System.Text.Json.Serialization;
using Bloxstrap.Integrations;
using DiscordRPC;

int count = 0;
void Check(bool passed) { if (!passed) throw new Exception($"Check {count+1} failed"); count++; }
var data = new ActivityData();
var session = PublicSession.From(data)!.Value;
Check(PublicSession.Parse(session.Secret) == session);
foreach (var value in new[] {null, "", "bad", "ry1:0:" + session.Job.ToString("N"), session.Secret + "&accessCode=secret", "ry1:1:"+Guid.Empty.ToString("N"), "https://example.org"})
    Check(PublicSession.Parse(value) == null);
Check(session.WebLink == $"https://www.roblox.com/games/start?placeId=189707&gameInstanceId={data.JobId}");
Check(session.PlayerLink == $"roblox://experiences/start?placeId=189707&gameInstanceId={data.JobId}");
var p = new RichPresence();
var handler = new Pages();
using var client = new HttpClient(handler);
var started=System.Diagnostics.Stopwatch.StartNew();
var stats = await session.FindAsync(client,default);
Check(started.ElapsedMilliseconds>=2900);
Check(stats?.Playing==18 && stats.MaxPlayers==30 && handler.Calls==2);
PublicSession.Apply(p,data,stats,true,false,true);
Check(p.Buttons==null && p.Secrets.JoinSecret==session.Secret);
Check(p.Party.Size==18 && p.Party.Max==30 && p.Party.Privacy==Party.PrivacySetting.Public);
PublicSession.Apply(p,data,stats,true,true,true);
Check(p.Buttons==null && p.Party.Privacy==Party.PrivacySetting.Private && p.Secrets.JoinSecret==session.Secret);
PublicSession.Apply(p,data,stats,false,false,true);
Check(p.Secrets==null && p.Buttons?.Length==1);
PublicSession.Apply(p,data,stats,true,false,false);
Check(p.Secrets==null && p.Buttons?.Length==2 && p.Buttons[0].Url==session.WebLink);
PublicSession.Apply(p,data,stats,true,true,false);
Check(p.Secrets==null && p.Buttons?.Length==1);
PublicSession.Apply(p,data,null,true,false,true);
Check(p.Party==null && p.Secrets==null && p.Buttons?.Length==2);
stats!.Playing=30;
PublicSession.Apply(p,data,stats,true,false,true);
Check(p.Party?.Size==30 && p.Secrets==null && p.Buttons?.Length==1);
PublicSession.Apply(p,data,null,true,true,true);
Check(p.Party==null && p.Secrets==null && p.Buttons?.Length==1);
foreach(var type in new[]{ServerType.Reserved,ServerType.Private}){
    data.ServerType=type;
    PublicSession.Apply(p,data,stats,true,false,true);
    Check(p.Party==null && p.Secrets==null && p.Buttons?.Length==1);
}
data.ServerType=ServerType.Public;
data.AccessCode="private";
Check(PublicSession.From(data)==null);
var miss=new PublicSession(189707,Guid.NewGuid());
Check(await miss.FindAsync(client,default)==null);
using var cancel=new CancellationTokenSource();
cancel.Cancel();
try { await session.FindAsync(client,cancel.Token); Check(false); }
catch(OperationCanceledException){ Check(true); }
var slowPages=new Pages();
using var slowClient=new HttpClient(slowPages);
using var interrupt=new CancellationTokenSource(150);
try { await session.FindAsync(slowClient,interrupt.Token); Check(false); }
catch(OperationCanceledException){ Check(slowPages.Calls==1); }
using var throttled=new HttpClient(new Throttled());
try { await session.FindAsync(throttled,default); Check(false); }
catch(HttpRequestException e){ Check(e.StatusCode==System.Net.HttpStatusCode.TooManyRequests); }
Console.WriteLine($"{count} checks passed");

internal class ActivityData
{
    public long PlaceId=189707;
    public string JobId="44444444-aaaa-4444-bbbb-555555555555";
    public ServerType ServerType;
    public string AccessCode="";
}
internal class Pages : HttpMessageHandler
{
    public int Calls;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage msg,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Calls++;
        var id=msg.RequestUri!.Query.Contains("cursor=next")?new ActivityData().JobId:Guid.NewGuid().ToString();
        return Task.FromResult(new HttpResponseMessage{Content=System.Net.Http.Json.JsonContent.Create(new{data=new[]{new{id,playing=18,maxPlayers=30}},nextPageCursor="next"})});
    }
}
internal class Throttled : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage msg,CancellationToken ct) =>
        Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.TooManyRequests));
}
