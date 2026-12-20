package cn.ios3.vela;
import java.util.Arrays;
public class ProtocolOrderTest {
 public static void main(String[] args){
  for(int i=0;i<4;i++){
    int[] order=ProtocolOrder.candidates(0,i);
    if(order[0]==i||order.length!=3||Arrays.stream(order).distinct().count()!=3)throw new AssertionError();
  }
  if(ProtocolOrder.candidates(1,1).length!=1)throw new AssertionError();
  System.out.println("PASS automatic and manual protocol sequence");
 }
}
