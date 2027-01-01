// 只有试场启用。游戏线程渲染与读取真正的相机，后台只拿到数组，按顺序交给编码器。
int originalPace=UnityEngine.Application.targetFrameRate,originalVsync=QualitySettings.vSyncCount;
const int filmWidth=960, filmHeight=540, filmDepth=5, filmSize=filmWidth*filmHeight*4;
var filmImages=new RenderTexture[filmDepth];
var filmReads=new UnityEngine.Rendering.AsyncGPUReadbackRequest[filmDepth];
var filmStatus=new int[filmDepth];
var filmPixels=new Unity.Collections.NativeArray<byte>[filmDepth];
var filmPool=new System.Collections.Concurrent.BlockingCollection<byte[]>(filmDepth);
var filmInput=new System.Collections.Concurrent.BlockingCollection<byte[]>(filmDepth);
System.Diagnostics.Process filmEncoder=null;
System.Threading.Tasks.Task filmWorker=null;
int filmNext=0,filmSent=0,filmWritten=0,filmWait=0;
double filmTransfer=0,filmPaint=0,filmBackPressure=0;
string filmFolder=null;
long StampFilm()=>System.Diagnostics.Stopwatch.GetTimestamp();
double FilmElapsed(long t)=>(StampFilm()-t)*1000d/System.Diagnostics.Stopwatch.Frequency;
void OpenFilm(string framePath){
    if(!SystemInfo.supportsAsyncGPUReadback)throw new NotSupportedException("这台设备没有异步取帧，请用逐图模式");
    filmFolder=System.IO.Path.GetDirectoryName(framePath);
    QualitySettings.vSyncCount=0;UnityEngine.Application.targetFrameRate=-1;
    string parameters="-nostdin -hide_banner -loglevel error -y -f rawvideo -pix_fmt rgba -s 960x540 -r 20 -i pipe:0 "
        +"-an -vf vflip -filter_threads 1 -c:v libx264rgb -threads 2 -pix_fmt bgr0 -crf 0 -preset ultrafast -g 20 take.mkv";
    var info=new System.Diagnostics.ProcessStartInfo("ffmpeg",parameters){
        WorkingDirectory=filmFolder,UseShellExecute=false,RedirectStandardInput=true,CreateNoWindow=true};
    filmEncoder=System.Diagnostics.Process.Start(info);
    var dest=filmEncoder.StandardInput.BaseStream;
    for(int j=0;j<filmDepth;j++){
        filmPool.Add(new byte[filmSize]);
        filmPixels[j]=new Unity.Collections.NativeArray<byte>(filmSize,Unity.Collections.Allocator.Persistent,Unity.Collections.NativeArrayOptions.UninitializedMemory);
        filmImages[j]=RenderTexture.GetTemporary(filmWidth,filmHeight,24,RenderTextureFormat.ARGB32);
    }
    filmWorker=System.Threading.Tasks.Task.Factory.StartNew(()=>{
        try{
            foreach(byte[] bytes in filmInput.GetConsumingEnumerable()){
                dest.Write(bytes,0,bytes.Length);
                filmWritten++;
                filmPool.Add(bytes);
            }
        }finally{dest.Dispose();}
    },System.Threading.CancellationToken.None,System.Threading.Tasks.TaskCreationOptions.LongRunning,System.Threading.Tasks.TaskScheduler.Default);
}
void SendOldest(){
    int at=filmSent%filmDepth;
    long stamp=StampFilm();
    if(System.Threading.Volatile.Read(ref filmStatus[at])==0){
        filmWait++;
        filmReads[at].WaitForCompletion();
        if(filmStatus[at]==0)filmStatus[at]=filmReads[at].hasError?-1:1;
    }
    if(filmStatus[at]<0)throw new InvalidOperationException("显存读回失败 "+filmSent);
    byte[] block;
    while(!filmPool.TryTake(out block,80)){
        if(filmWorker.IsCompleted)filmWorker.GetAwaiter().GetResult();
        if(FilmElapsed(stamp)>12000)throw new TimeoutException("编码器未取帧");
    }
    filmBackPressure+=FilmElapsed(stamp);
    stamp=StampFilm();
    filmPixels[at].CopyTo(block);
    filmInput.Add(block);
    filmSent++;
    filmTransfer+=FilmElapsed(stamp);
}
void CloseFilm(){
    try{
        if(filmEncoder==null)return;
        while(filmSent<filmNext)SendOldest();
        filmInput.CompleteAdding();
        if(filmWorker==null||!filmWorker.Wait(30000))throw new TimeoutException("录像写入超时");
        if(!filmEncoder.WaitForExit(30000)||filmEncoder.ExitCode!=0||filmWritten!=filmNext)
            throw new InvalidOperationException("录像未能正常收束 "+filmWritten+" / "+filmNext);
        System.IO.File.WriteAllText(System.IO.Path.Combine(filmFolder,"footage.json"),Newtonsoft.Json.JsonConvert.SerializeObject(
            new{originalPace,originalVsync,width=filmWidth,height=filmHeight,fps=20,frames=filmWritten,
                bytes=new System.IO.FileInfo(System.IO.Path.Combine(filmFolder,"take.mkv")).Length,
                filmWait,filmBackPressure,filmTransfer,filmPaint}));
    }finally{
        if(filmFolder!=null){QualitySettings.vSyncCount=originalVsync;UnityEngine.Application.targetFrameRate=originalPace;}
        filmInput.CompleteAdding();
        if(filmEncoder!=null&&!filmEncoder.HasExited)filmEncoder.Kill();
        if(filmWorker!=null&&!filmWorker.IsCompleted)try{filmWorker.Wait(5000);}catch{}
        for(int j=filmSent;j<filmNext;j++){
            int at=j%filmDepth;
            if(filmStatus[at]==0)filmReads[at].WaitForCompletion();
        }
        for(int j=0;j<filmDepth;j++){
            if(filmPixels[j].IsCreated)filmPixels[j].Dispose();
            if(filmImages[j]!=null)RenderTexture.ReleaseTemporary(filmImages[j]);
        }
        filmEncoder?.Dispose();
        filmInput.Dispose();filmPool.Dispose();
    }
}
