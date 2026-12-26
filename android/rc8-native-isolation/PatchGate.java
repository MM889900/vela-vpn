import java.util.*;
import org.jf.dexlib2.*;
import org.jf.dexlib2.iface.*;
import org.jf.dexlib2.iface.instruction.*;
import org.jf.dexlib2.iface.reference.*;
import org.jf.dexlib2.immutable.*;
import org.jf.dexlib2.immutable.reference.*;
import org.jf.dexlib2.builder.*;
import org.jf.dexlib2.builder.instruction.*;
class PatchGate {
 static final String MAIN="Lcn/ios3/vela/MainActivity;",VPN="Lcn/ios3/vela/OlvuVpn;",GATE="Lcn/ios3/vela/NativeEngineGate;",WG="Lcom/wireguard/android/backend/GoBackend;";
 static int eager=0,lazy=0,order=0,load=0,label=0,hint=0;
 static boolean meth(Instruction i,String type,String name){return i instanceof ReferenceInstruction q&&q.getReference() instanceof MethodReference r&&r.getDefiningClass().equals(type)&&r.getName().equals(name);}
 static boolean field(Instruction i,String type,String name){return i instanceof ReferenceInstruction q&&q.getReference() instanceof FieldReference r&&r.getDefiningClass().equals(type)&&r.getName().equals(name);}
 static BuilderInstruction35c call(int count,int c,int d,String name,List<String> params,String ret){return new BuilderInstruction35c(Opcode.INVOKE_STATIC,count,c,d,0,0,0,new ImmutableMethodReference(GATE,name,params,ret));}
 static Method patch(Method m){
  if(m.getImplementation()==null)return m;
  String cls=m.getDefiningClass(),name=m.getName();
  boolean relevant=cls.equals(MAIN)||cls.equals(VPN);
  if(!relevant)return m;
  var b=new MutableMethodImplementation(m.getImplementation());
  var ins=b.getInstructions();
  boolean changed=false;
  for(int x=0;x<ins.size();x++){
   var i=ins.get(x);
   if(cls.equals(MAIN)&&name.equals("onCreate")&&i.getOpcode()==Opcode.NEW_INSTANCE&&i instanceof ReferenceInstruction q&&q.getReference() instanceof TypeReference t&&t.getType().equals(WG)){
    if(!(i instanceof OneRegisterInstruction n)||n.getRegisterA()!=1||!meth(ins.get(x+1),MAIN,"getApplicationContext")||ins.get(x+2).getOpcode()!=Opcode.MOVE_RESULT_OBJECT||!meth(ins.get(x+3),WG,"<init>")||!field(ins.get(x+4),MAIN,"backend"))throw new AssertionError("unexpected onCreate");
    b.replaceInstruction(x,call(0,0,0,"currentWire",List.of(),WG));
    b.replaceInstruction(x+1,new BuilderInstruction11x(Opcode.MOVE_RESULT_OBJECT,1));
    b.replaceInstruction(x+2,new BuilderInstruction10x(Opcode.NOP));
    b.replaceInstruction(x+3,new BuilderInstruction10x(Opcode.NOP));
    eager++;changed=true;x+=3;continue;
   }
   if(cls.equals(MAIN)&&name.startsWith("lambda$connect")&&i.getOpcode()==Opcode.IGET_OBJECT&&field(i,MAIN,"backend")&&i instanceof TwoRegisterInstruction t&&t.getRegisterA()==14&&t.getRegisterB()==1){
    if(!meth(ins.get(x+2),WG,"setState"))throw new AssertionError("unexpected wire connect");
    b.replaceInstruction(x,call(1,1,0,"wire",List.of("Landroid/content/Context;"),WG));
    b.addInstruction(x+1,new BuilderInstruction11x(Opcode.MOVE_RESULT_OBJECT,14));
    b.addInstruction(x+2,new BuilderInstruction22c(Opcode.IPUT_OBJECT,14,1,new ImmutableFieldReference(MAIN,"backend",WG)));
    lazy++;changed=true;x+=2;continue;
   }
   if(cls.equals(MAIN)&&name.startsWith("lambda$connect")&&meth(i,"Lcn/ios3/vela/ProtocolOrder;","candidates")){
    if(!(i instanceof FiveRegisterInstruction f)||f.getRegisterCount()!=2)throw new AssertionError("candidate regs");
    b.replaceInstruction(x,call(2,f.getRegisterC(),f.getRegisterD(),"candidates",List.of("I","I"),"[I"));
    order++;changed=true;continue;
   }
   if(cls.equals(VPN)&&name.equals("launch")&&meth(i,"Ljava/lang/System;","loadLibrary")){
    if(!(i instanceof FiveRegisterInstruction f)||f.getRegisterCount()!=1)throw new AssertionError("loader regs");
    b.replaceInstruction(x,call(1,f.getRegisterC(),0,"loadOlvu",List.of("Ljava/lang/String;"),"V"));
    load++;changed=true;continue;
   }
   if(cls.equals(MAIN)&&i.getOpcode()==Opcode.CONST_STRING&&i instanceof ReferenceInstruction q&&q.getReference() instanceof StringReference s&&i instanceof OneRegisterInstruction n){
    if(s.getString().equals("OLVU 3.0 · RC7 · 31")){
      b.replaceInstruction(x,new BuilderInstruction21c(Opcode.CONST_STRING,n.getRegisterA(),new ImmutableStringReference("OLVU 3.0 · RC8 · 32")));label++;changed=true;
    }else if(s.getString().equals("所选协议不可用或无法验证连接，请检查节点设置")){
      b.replaceInstruction(x,new BuilderInstruction21c(Opcode.CONST_STRING,n.getRegisterA(),new ImmutableStringReference("所选协议不可用或无法验证连接；切换 WireGuard 与 VLESS/SS 时请完全退出并重新打开客户端。")));hint++;changed=true;
    }
   }
  }
  if(!changed)return m;
  return new ImmutableMethod(m.getDefiningClass(),m.getName(),m.getParameters(),m.getReturnType(),m.getAccessFlags(),m.getAnnotations(),m.getHiddenApiRestrictions(),b);
 }
 public static void main(String[] args)throws Exception{
  var d=DexFileFactory.loadDexFile("base.dex",null);var h=DexFileFactory.loadDexFile("helper-dex/classes.dex",null);
  List<ClassDef> all=new ArrayList<>();
  for(var c:d.getClasses()){
    if(c.getType().equals(MAIN)||c.getType().equals(VPN)){
      List<Method> methods=new ArrayList<>();
      for(var m:c.getMethods())methods.add(patch(m));
      all.add(new ImmutableClassDef(c.getType(),c.getAccessFlags(),c.getSuperclass(),c.getInterfaces(),c.getSourceFile(),c.getAnnotations(),c.getFields(),methods));
    }else all.add(c);
  }
  all.addAll(h.getClasses());
  System.out.println("patch counts: eager="+eager+" lazy="+lazy+" order="+order+" load="+load+" label="+label+" hint="+hint);
  if(eager!=1||lazy!=1||order!=1||load!=1||label!=1||hint!=1)throw new AssertionError("patch counts mismatch");
  DexFileFactory.writeDexFile("new.dex",new ImmutableDexFile(d.getOpcodes(),all));
  var out=DexFileFactory.loadDexFile("new.dex",null);
  if(out.getClasses().size()!=d.getClasses().size()+h.getClasses().size())throw new AssertionError("missing class");
  System.out.println("PASS: verified updated DEX and preserved class count");
 }
}
