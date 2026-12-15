using System;using System.Collections.Generic;using System.Diagnostics;using System.IO;using System.Globalization;
struct P3{ public float x,y,z; public char e; }
class Big{
 static List<P3> P(string path){
  var l=new List<P3>();
  foreach(var r in File.ReadLines(path)){
   if(r.Length<54)continue; string rec=r.Substring(0,6).Trim();
   if(rec!="ATOM"&&rec!="HETATM")continue;
   string el=r.Length>=78?r.Substring(76,2).Trim():"";
   if(el.Length==0)el=r.Substring(12,2).Trim();
   P3 a; a.x=float.Parse(r.Substring(30,8),CultureInfo.InvariantCulture);
   a.y=float.Parse(r.Substring(38,8),CultureInfo.InvariantCulture);
   a.z=float.Parse(r.Substring(46,8),CultureInfo.InvariantCulture);
   a.e=el.Length>0?char.ToUpperInvariant(el[0]):'C';
   l.Add(a);
  }
  return l;
 }
 static void Main(){
  var prot=P("/tmp/6VXX.pdb");
  Console.WriteLine("6VXX 全原子 "+prot.Count);
  double cx=0,cy=0,cz=0; foreach(var p in prot){cx+=p.x;cy+=p.y;cz+=p.z;}
  cx/=prot.Count;cy/=prot.Count;cz/=prot.Count;
  var lig=new List<P3>(); var rnd=new Random(1);
  for(int i=0;i<40;i++){P3 a;a.x=(float)(cx+rnd.NextDouble()*8-4);a.y=(float)(cy+rnd.NextDouble()*8-4);a.z=(float)(cz+rnd.NextDouble()*8-4);a.e='C';lig.Add(a);}
  long pairs=(long)prot.Count*lig.Count;
  Console.WriteLine("距离对 "+pairs.ToString("N0"));
  var sw=Stopwatch.StartNew(); int N=30; double tot=0;
  for(int k=0;k<N;k++){
   tot=0;
   for(int i=0;i<lig.Count;i++){P3 l=lig[i];
    for(int j=0;j<prot.Count;j++){P3 p=prot[j];
     float dx=l.x-p.x,dy=l.y-p.y,dz=l.z-p.z;float r2=dx*dx+dy*dy+dz*dz;
     if(r2>=64f)continue; float r=(float)Math.Sqrt(r2); float d=r-3.8f;
     float e=-0.035579f*(float)Math.Exp(-((d/0.5f)*(d/0.5f)))-0.005156f*(float)Math.Exp(-(((d-3f)/2f)*((d-3f)/2f)));
     if(d<0)e+=0.840245f*d*d; tot+=e;
    }}
  }
  sw.Stop();
  double ms=sw.Elapsed.TotalMilliseconds/N;
  Console.WriteLine("22812原子朴素打分: "+ms.ToString("F2")+" ms/frame  score="+tot.ToString("F2"));
  Console.WriteLine("60fps占用 "+(ms/16.67*100).ToString("F1")+"%");
  // 网格版
  var buckets=new Dictionary<long,List<int>>();
  const float CELL=8f;
  for(int i=0;i<prot.Count;i++){
   long ix=(long)Math.Floor(prot[i].x/CELL),iy=(long)Math.Floor(prot[i].y/CELL),iz=(long)Math.Floor(prot[i].z/CELL);
   long key=(ix+512)*1048576L+(iy+512)*1024L+(iz+512);
   List<int> lst; if(!buckets.TryGetValue(key,out lst)){lst=new List<int>();buckets[key]=lst;}
   lst.Add(i);
  }
  Console.WriteLine("网格桶数 "+buckets.Count);
  sw.Restart();
  for(int k=0;k<N;k++){
   tot=0;
   for(int i=0;i<lig.Count;i++){P3 l=lig[i];
    long bx=(long)Math.Floor(l.x/CELL),by=(long)Math.Floor(l.y/CELL),bz=(long)Math.Floor(l.z/CELL);
    for(long ax=-1;ax<=1;ax++)for(long ay=-1;ay<=1;ay++)for(long az=-1;az<=1;az++){
     long key=(bx+ax+512)*1048576L+(by+ay+512)*1024L+(bz+az+512);
     List<int> lst; if(!buckets.TryGetValue(key,out lst))continue;
     for(int m=0;m<lst.Count;m++){P3 p=prot[lst[m]];
      float dx=l.x-p.x,dy=l.y-p.y,dz=l.z-p.z;float r2=dx*dx+dy*dy+dz*dz;
      if(r2>=64f)continue; float r=(float)Math.Sqrt(r2); float d=r-3.8f;
      float e=-0.035579f*(float)Math.Exp(-((d/0.5f)*(d/0.5f)))-0.005156f*(float)Math.Exp(-(((d-3f)/2f)*((d-3f)/2f)));
      if(d<0)e+=0.840245f*d*d; tot+=e;
     }
    }}
  }
  sw.Stop();
  double ms2=sw.Elapsed.TotalMilliseconds/N;
  Console.WriteLine("22812原子网格打分: "+ms2.ToString("F2")+" ms/frame");
  Console.WriteLine("加速比 "+(ms/ms2).ToString("F1")+"x  60fps占用 "+(ms2/16.67*100).ToString("F1")+"%");
 }
}
