using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Globalization;

class Vina2
{
    public struct Xs { public float R; public int Hyd, Acc, Don;
        public Xs(float r,int h,int a,int d){R=r;Hyd=h;Acc=a;Don=d;} }
    public static readonly Dictionary<string,Xs> T = new Dictionary<string,Xs>{
        {"C_H",new Xs(1.9f,1,0,0)},{"C_P",new Xs(1.9f,0,0,0)},{"N_P",new Xs(1.8f,0,0,0)},
        {"N_D",new Xs(1.8f,0,0,1)},{"N_A",new Xs(1.8f,0,1,0)},{"N_DA",new Xs(1.8f,0,1,1)},
        {"O_P",new Xs(1.7f,0,0,0)},{"O_D",new Xs(1.7f,0,0,1)},{"O_A",new Xs(1.7f,0,1,0)},
        {"O_DA",new Xs(1.7f,0,1,1)},{"S_P",new Xs(2.0f,0,0,0)},{"P_P",new Xs(2.1f,0,0,0)},
        {"F_H",new Xs(1.5f,1,0,0)},{"Cl_H",new Xs(1.8f,1,0,0)},
        {"Br_H",new Xs(2.0f,1,0,0)},{"I_H",new Xs(2.2f,1,0,0)},
    };
    const float WG1=-0.035579f, WG2=-0.005156f, WREP=0.840245f;
    const float WHY=-0.035069f, WHB=-0.587439f;
    const float CUT=8.0f, CUT2=CUT*CUT;
    static float Gauss(float x,float w){float t=x/w;return (float)Math.Exp(-(t*t));}
    static float SS(float bad,float good,float x){ if(x<=bad)return 0f; if(x>=good)return 1f; return (x-bad)/(good-bad);}

    public struct Atom{ public float X,Y,Z; public Xs Ty; }

    // 朴素 O(N*M)
    public static float Naive(Atom[] lig, Atom[] prot)
    {
        float tot=0f;
        for(int i=0;i<lig.Length;i++){ var l=lig[i];
            for(int j=0;j<prot.Length;j++){ var p=prot[j];
                float dx=l.X-p.X,dy=l.Y-p.Y,dz=l.Z-p.Z;
                float r2=dx*dx+dy*dy+dz*dz; if(r2>=CUT2)continue;
                tot+=Pair(l.Ty,p.Ty,(float)Math.Sqrt(r2));
            }}
        return tot;
    }
    static float Pair(Xs a, Xs b, float r){
        float d=r-(a.R+b.R);
        float e=WG1*Gauss(d,0.5f)+WG2*Gauss(d-3f,2f);
        if(d<0f) e+=WREP*d*d;
        if(a.Hyd==1&&b.Hyd==1) e+=WHY*SS(1.5f,0.5f,d);
        if((a.Acc==1&&b.Don==1)||(a.Don==1&&b.Acc==1)) e+=WHB*SS(0f,0.7f,d);
        return e;
    }
}

// 空间网格：把蛋白原子分桶，只查配体附近 27 个桶
class Grid
{
    public const float CELL = 8.0f;
    Dictionary<long,List<int>> buckets = new Dictionary<long,List<int>>();
    Vina2.Atom[] prot;
    public int MaxBucket = 0, BucketCount = 0;
    public Grid(Vina2.Atom[] p){
        prot=p;
        for(int i=0;i<p.Length;i++){
            long k=Key(p[i].X,p[i].Y,p[i].Z);
            List<int> lst;
            if(!buckets.TryGetValue(k,out lst)){ lst=new List<int>(); buckets[k]=lst; BucketCount++; }
            lst.Add(i);
            if(lst.Count>MaxBucket) MaxBucket=lst.Count;
        }
    }
    static long Key(float x,float y,float z){
        long ix=(long)Math.Floor(x/CELL), iy=(long)Math.Floor(y/CELL), iz=(long)Math.Floor(z/CELL);
        return (ix+512)*1048576L + (iy+512)*1024L + (iz+512);
    }
    public int QueryCount = 0;
    public float Score(Vina2.Atom[] lig){
        float tot=0f;
        for(int i=0;i<lig.Length;i++){
            var l=lig[i];
            long bx=(long)Math.Floor(l.X/CELL), by=(long)Math.Floor(l.Y/CELL), bz=(long)Math.Floor(l.Z/CELL);
            for(long dx=-1;dx<=1;dx++) for(long dy=-1;dy<=1;dy++) for(long dz=-1;dz<=1;dz++){
                long k=(bx+dx+512)*1048576L+(by+dy+512)*1024L+(bz+dz+512);
                List<int> lst;
                if(!buckets.TryGetValue(k,out lst)) continue;
                for(int m=0;m<lst.Count;m++){
                    var p=prot[lst[m]];
                    float ax=l.X-p.X,ay=l.Y-p.Y,az=l.Z-p.Z;
                    float r2=ax*ax+ay*ay+az*az; if(r2>=(8f*8f))continue;
                    QueryCount++;
                    float d=(float)Math.Sqrt(r2)-(l.Ty.R+p.Ty.R);
                    float e=-0.035579f*(float)Math.Exp(-((d/0.5f)*(d/0.5f)))
                            -0.005156f*(float)Math.Exp(-(((d-3f)/2f)*((d-3f)/2f)));
                    if(d<0f) e+=0.840245f*d*d;
                    if(l.Ty.Hyd==1&&p.Ty.Hyd==1){
                        float s = d<=0.5f?0f : d>=1.5f?1f : (d-1.5f)/(0.5f-1.5f);
                        e+=-0.035069f*s;
                    }
                    if((l.Ty.Acc==1&&p.Ty.Don==1)||(l.Ty.Don==1&&p.Ty.Acc==1)){
                        float s = d<=0f?0f : d>=0.7f?1f : d/0.7f;
                        e+=-0.587439f*s;
                    }
                    tot+=e;
                }
            }
        }
        return tot;
    }
}

class Bench2
{
    static List<Vina2.Atom> Parse(string path,string het,bool lig)
    {
        var l=new List<Vina2.Atom>();
        foreach(var raw in File.ReadLines(path)){
            if(raw.Length<54)continue;
            string rec=raw.Substring(0,6).Trim();
            if(rec!="ATOM"&&rec!="HETATM")continue;
            if(lig){ if(rec!="HETATM")continue; if(raw.Substring(17,4).Trim()!=het)continue; }
            else { if(rec!="ATOM")continue; }
            string el=raw.Length>=78?raw.Substring(76,2).Trim():"";
            if(el.Length==0) el=raw.Substring(12,2).Trim();
            char e0=el.Length>0?char.ToUpperInvariant(el[0]):'C';
            string xs = e0=='C'?"C_P":e0=='N'?"N_DA":e0=='O'?"O_DA":e0=='S'?"S_P":e0=='F'?"F_H":e0=='P'?"P_P":"C_P";
            l.Add(new Vina2.Atom{
                X=float.Parse(raw.Substring(30,8),CultureInfo.InvariantCulture),
                Y=float.Parse(raw.Substring(38,8),CultureInfo.InvariantCulture),
                Z=float.Parse(raw.Substring(46,8),CultureInfo.InvariantCulture),
                Ty=Vina2.T[xs]});
        }
        return l;
    }

    static void Run(string pdb,string het)
    {
        var prot=Parse(pdb,het,false); var lig=Parse(pdb,het,true);
        if(lig.Count==0){Console.WriteLine($"{pdb}: 无配体 {het}");return;}
        var pa=prot.ToArray(); var la=lig.ToArray();
        Console.WriteLine($"\n=== {Path.GetFileName(pdb)}  het={het} ===");
        Console.WriteLine($"蛋白 {pa.Length} 原子, 配体 {la.Length} 原子, 朴素对数 {pa.Length*la.Length:N0}");

        for(int i=0;i<3;i++){Vina2.Naive(la,pa);}
        int N=100;
        var sw=Stopwatch.StartNew();
        float sN=0;
        for(int i=0;i<N;i++) sN=Vina2.Naive(la,pa);
        sw.Stop();
        double tNaive=sw.Elapsed.TotalMilliseconds/N;
        Console.WriteLine($"  朴素:      {tNaive,8:F3} ms/frame  score={sN:F3}");

        var g=new Grid(pa);
        for(int i=0;i<3;i++){g.QueryCount=0;g.Score(la);}
        int qFirst=g.QueryCount;
        sw.Restart(); float sG=0;
        for(int i=0;i<N;i++){sG=g.Score(la);}
        sw.Stop();
        double tGrid=sw.Elapsed.TotalMilliseconds/N;
        Console.WriteLine($"  空间网格:  {tGrid,8:F3} ms/frame  score={sG:F3}  实际对数={qFirst:N0} ({100.0*qFirst/(pa.Length*la.Length):F1}%)");
        Console.WriteLine($"  加速比:    {tNaive/tGrid:F1}x   桶数={g.BucketCount} 最大桶={g.MaxBucket}");
        Console.WriteLine($"  60fps占用: 朴素 {tNaive/16.67*100:F1}%  网格 {tGrid/16.67*100:F2}%");
    }

    static void Main(string[] args)
    {
        Run("/tmp/1HVR.pdb","XK2");
        Run("/tmp/1M17.pdb","AQ4");
        Run("/tmp/6LU7.pdb","PJE");
        // 大蛋白压力测试：6VXX 刺突 22812 原子，借用 XK2 配体只测性能
        Run("/tmp/6VXX.pdb","XK2");
    }
}
