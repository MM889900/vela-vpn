package cn.ios3.vela;
public class LinkHealthTest{
 public static void main(String[] args){
  LinkHealth h=new LinkHealth();
  h.connected(0);
  assert !h.due(19999)&&h.due(20000);
  assert !h.failed(false,20000)&&h.suspect();
  assert !h.due(24999)&&h.due(25000);
  assert !h.failed(false,25000);
  assert !h.failed(true,30000)&&!h.suspect();
  assert !h.failed(false,50000)&&!h.failed(false,55000)&&h.failed(false,60000);
  assert h.retry(60000)==2000&&h.retry(62000)==4000;
  h.connected(70000);
  assert h.retry(80000)==8000&&h.retry(90000)==-1;
  assert h.retry(360000)==2000;
  for(int x:new int[]{408,429,500,502,503,504})assert LinkHealth.temporary(x);
  for(int x:new int[]{200,400,401,403,404,409})assert !LinkHealth.temporary(x);
  assert LinkHealth.stale(67000,2000)&&!LinkHealth.stale(66999,2000);
  System.out.println("LinkHealth checks passed");
 }
}
