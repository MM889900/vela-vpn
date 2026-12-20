namespace Vela;
public static class Order {
 public static int[] Try(int mode,int failed)=>mode!=0?new[]{mode}:failed switch{1=>new[]{2,3,1},2=>new[]{3,1,2},3=>new[]{1,2,3},_=>new[]{1,2,3}};
}
