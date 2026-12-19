using System;
public class Checks {
 static int n;
 static void Check(bool ok){if(!ok)throw new Exception("Test "+n);n++;}
 public static void Main(){
  var team=new ulong[]{10,20};var all=new ulong[]{10,20,30,40};
  var three=new ulong[]{10,20,30};var first=new byte[]{0,1};
  Check(Seats.Extra(10,10,30,false,three,team,first)==2);
  Check(Seats.Extra(10,10,40,false,all,three,new byte[]{0,1,2})==3);
  Check(Seats.Extra(10,10,40,false,all,three,new byte[]{0,2,3})==1);
  Check(Seats.Extra(10,10,30,false,all,team,first)==2);
  Check(Seats.Extra(10,10,30,true,three,team,first)<0);
  Check(Seats.Extra(10,10,40,false,three,team,first)<0);
  Check(Seats.Extra(10,10,10,false,three,team,first)<0);
  Check(Seats.Extra(10,20,30,false,three,team,first)<0);
  Check(Seats.Extra(10,10,20,false,three,team,first)<0);
  Check(Seats.Extra(10,10,30,false,three,team,new byte[]{0,0})<0);
  Check(Seats.Extra(10,10,30,false,three,team,new byte[]{0,4})<0);
  Check(Seats.Extra(10,10,50,false,new ulong[]{10,20,30,40,50},all,new byte[]{0,1,2,3})<0);
  Check(Seats.Extra(10,10,20,false,team,new ulong[]{10},new byte[]{0})<0);
  Check(Seats.CanExpand(2,2)); Check(!Seats.CanExpand(2,4)); Check(!Seats.CanExpand(4,2));
  var f=new Refresh();
  Check(!f.Take(91,1000,true));
  f.Start(91,1000);
  Check(!f.Take(91,2199,false));
  Check(f.Take(91,2200,false));
  Check(!f.Take(91,2201,false));
  Check(f.Take(91,6200,false));
  Check(!f.Take(91,15000,false));
  Check(f.Take(91,15000,true));
  Check(!f.Take(91,17500,true));
  Check(f.Take(91,18000,true));
  Check(!f.Take(92,25000,true));
  f.Start(91,26000);f.Clear();
  Check(!f.Take(91,55000,false));
  f.Start(91,56000);f.Start(92,57000);
  Check(!f.Take(92,58000,false));
  Check(f.Take(92,58200,false));
  var w=new SpawnWindow();
  Check(!w.Try(0,3,2,1,false,true,0,0,0));
  w.Begin(1000);
  Check(!w.Try(1001,2,1,0,false,true,0,0,0));
  Check(!w.Try(1001,3,1,2,false,true,0,0,0));
  Check(!w.Try(1001,3,2,1,false,false,0,0,0));
  Check(!w.Try(1001,3,2,1,false,true,1,0,0));
  Check(!w.Try(1001,3,2,1,false,true,0,1,0));
  Check(w.Try(1001,3,2,1,false,true,0,0,0));
  Check(!w.Try(1002,3,2,1,false,true,0,0,0));
  w.Begin(1000);
  Check(!w.Try(1010,4,3,1,true,true,0,0,0));
  Check(!w.Try(1011,4,3,1,false,true,0,0,0));
  w.Begin(1000);
  Check(!w.Try(13001,4,3,2,false,true,0,0,0));
  w.Begin(1000);
  Check(w.Try(1002,4,3,2,false,true,0.2f,0.1f,0.05f));
  Console.WriteLine(n+" passed");
 }
}


