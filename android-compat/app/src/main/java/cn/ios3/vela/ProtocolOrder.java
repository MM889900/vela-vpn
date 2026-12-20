package cn.ios3.vela;
final class ProtocolOrder {
 static int[] candidates(int selected,int failed){
  if(selected!=0)return new int[]{selected};
  if(failed==1)return new int[]{2,3,1};
  if(failed==2)return new int[]{3,1,2};
  return new int[]{1,2,3};
 }
}
