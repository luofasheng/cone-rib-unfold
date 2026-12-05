using System; using System.IO; using System.Globalization; using System.Text; using ConeRib;
class P {
  static string F(double v){return v.ToString("0.###",CultureInfo.InvariantCulture);}
  static void Run(string tag, Inputs i, string dir){
    Result r = Unfold.Compute(i);
    var sb=new StringBuilder();
    sb.Append("{\"tag\":\""+tag+"\",\"ok\":"+(r.Ok?"true":"false")+",\"error\":\""+r.Error+"\"");
    if(r.Ok){
      string[] k={"Dm","dm","H","L","Rb","Rs","ThetaDeg","PieceAngleDeg","ConeAngleDeg","GapSmall","GapBig","GapSmallStraight","BigEdgeFull","SmallEdgeFull","BigEdgePiece","SmallEdgePiece","Chord","EdgeHeight","BottomInset","TopSagitta","BottomSagitta","BBoxW","BBoxH","Perimeter","Area","WeightPiece","WeightRect","WeightTotal","FlangeFlat","SuggestedBD","CenterR","ApexX","ApexY"};
      double[] v={r.Dm,r.dm,r.H,r.L,r.Rb,r.Rs,r.ThetaDeg,r.PieceAngleDeg,r.ConeAngleDeg,r.GapSmall,r.GapBig,r.GapSmallStraight,r.BigEdgeFull,r.SmallEdgeFull,r.BigEdgePiece,r.SmallEdgePiece,r.Chord,r.EdgeHeight,r.BottomInset,r.TopSagitta,r.BottomSagitta,r.BBoxW,r.BBoxH,r.Perimeter,r.Area,r.WeightPiece,r.WeightRect,r.WeightTotal,r.FlangeFlat,r.SuggestedBD,r.CenterR,r.Apex.X,r.Apex.Y};
      for(int j=0;j<k.Length;j++) sb.Append(",\""+k[j]+"\":"+F(v[j]));
      sb.Append(",\"MaxN\":"+r.MaxN+",\"MaxNPerPiece\":"+r.MaxNPerPiece+",\"MaxNForP\":"+r.MaxNForP);
      sb.Append(",\"RibsPerPiece\":"+r.RibsPerPiece+",\"nCut\":"+r.Cut.Count+",\"VNotches\":"+r.VNotches+",\"VSkipped\":"+r.VSkipped);
      sb.Append(",\"HasCenter\":"+(r.HasCenter?"true":"false")+",\"nMark\":0,\"nCenter\":"+r.Center.Count);
      if(i.TextOn){ var an=Dxf.AnnotationLines(i); sb.Append(",\"text0\":\""+an[0]+"\",\"text1\":\""+an[1]+"\",\"text2\":\""+an[2]+"\""); }
      int nMark=0,nRib=0; foreach(Seg s in r.Extra){ if(s.Layer=="MARK") nMark++; if(s.Layer=="RIB") nRib++; }
      sb.Append(",\"marks\":"+nMark+",\"ribs\":"+nRib);
      // orientation: small-end (top) Y should be > big-end (bottom) Y
      sb.Append(",\"topIsSmall\":"+(r.TopLeft.Y>r.BotLeft.Y?"true":"false"));
      sb.Append(",\"apexAbove\":"+(r.HasCenter && r.Apex.Y>r.MaxY-1e-6?"true":"false"));
      string fn=Path.Combine(dir,tag+"__"+Dxf.DefaultName(i,r)); Dxf.Save(r,i,fn); sb.Append(",\"dxf\":\""+fn+"\"");
      double maxgap=0; for(int j=0;j<r.Cut.Count;j++){var a=r.Cut[j].B; var b=r.Cut[(j+1)%r.Cut.Count].A; maxgap=Math.Max(maxgap,(a-b).Len());}
      sb.Append(",\"maxJoinGap\":"+maxgap.ToString("E2",CultureInfo.InvariantCulture));
      // V geometry: find sharp inward corners near bottom, width/depth
      sb.Append(",\"vWidthMeas\":0,\"vDepthMeas\":0");
    }
    sb.Append(",\"warnings\":[");for(int j=0;j<r.Warnings.Count;j++){if(j>0)sb.Append(",");sb.Append("\""+r.Warnings[j].Replace("\"","'")+"\"");} sb.Append("]}");
    Console.WriteLine(sb.ToString());
  }
  static void Main(string[] a){
    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    string dir=a[0]; Directory.CreateDirectory(dir);
    var i=new Inputs{D=1100,d=1000,t=1,H=650,n=0,p=2,FlangeOn=false,RibLines=false,RibMarks=false,BendLayer=false,VNotchOn=false,CenterOn=true}; Run("logitrace",i,dir);
    i=new Inputs{D=600,d=500,t=0.4,H=400,n=24,p=1}; Run("rib_p1",i,dir);
    i=new Inputs{D=600,d=500,t=0.4,H=400,n=24,p=2}; Run("rib_p2",i,dir);
    i=new Inputs{D=600,d=500,t=0.4,UseH=false,L=401,n=24,p=4}; Run("rib_p4_L",i,dir);
    i=new Inputs{D=600,d=500,t=0.4,H=400,n=42,p=2}; Run("rib_toomany",i,dir);
    i=new Inputs{D=600,d=500,t=0.4,H=400,n=25,p=2}; Run("rib_notdiv",i,dir);
    i=new Inputs{D=1100,d=1000,t=0.4,H=650,n=40,p=2}; Run("rib_big",i,dir);
    i=new Inputs{D=1250,d=1150,t=0.4,H=683.2,n=96,p=4}; Run("rib_1250",i,dir);
    i=new Inputs{D=1500,d=1400,t=0.4,H=640,n=115,p=5,Flange=7}; Run("rib_1500",i,dir);
    i=new Inputs{D=1400,d=1200,t=0.4,H=685,n=24,p=4}; Run("rib_1200x1400",i,dir);
    i=new Inputs{D=1400,d=1200,t=0.4,UseH=false,L=685,n=24,p=4}; Run("rib_1200x1400_L",i,dir);
    i=new Inputs{D=1400.5,d=1200,t=0.4,H=685.25,n=24,p=4}; Run("rib_fmt",i,dir);
    Console.Error.WriteLine("SuggestedBD(0.4)="+Unfold.SuggestedBendDeduction(0.4).ToString("0.#####",CultureInfo.InvariantCulture));
  }
}
