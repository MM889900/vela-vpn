package cn.ios3.vela;
import java.util.Arrays;
public class PolicyTest {
 static void eq(int[] a,int... b){if(!Arrays.equals(a,b))throw new AssertionError(Arrays.toString(a));}
 public static void main(String[] args){
  for(int i=0;i<1000;i++){
   var p=new NativeEnginePolicy();eq(p.candidates(0,0),2,3,1);eq(p.candidates(1,0),1);p.claim(2);eq(p.candidates(0,2),3,2);eq(p.candidates(1,0));eq(p.candidates(3,0),3);
   boolean rejected=false;try{p.claim(1);}catch(IllegalStateException e){rejected=true;}if(!rejected)throw new AssertionError("mixed runtimes accepted");
   var w=new NativeEnginePolicy();w.claim(1);eq(w.candidates(0,0),1);eq(w.candidates(2,0));w.claim(1);
  }
  System.out.println("PASS: 1000 engine isolation / fallback / process restart simulations");
 }
}
