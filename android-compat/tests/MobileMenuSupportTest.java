package cn.ios3.vela;
import java.util.HashSet;
import java.util.Set;
public final class MobileMenuSupportTest {
    static void check(boolean result){if(!result)throw new AssertionError();}
    static double component(int v){double c=v/255.0;return c<=.04045?c/12.92:Math.pow((c+.055)/1.055,2.4);}
    static double luminance(int c){return .2126*component((c>>16)&255)+.7152*component((c>>8)&255)+.0722*component(c&255);}
    public static void main(String[] args){
        Set<Integer> colors=new HashSet<>();
        for(String s:new String[]{"member","routes","renew","orders","devices","settings","support"}){
            int fg=MenuPalette.foreground(s,true),bg=MenuPalette.background(s,true);
            check(colors.add(fg));check((luminance(bg)+.05)/(luminance(fg)+.05)>=3.0);
            check(MenuPalette.foreground(s,false)==0xff3157ce);check(MenuPalette.background(s,false)==0xffedf2ff);
        }
        check(MobileSupportPolicy.draft("  需要帮助  ").equals("需要帮助"));
        check(MobileSupportPolicy.draft("a".repeat(1500)).length()==1500);
        for(String item:new String[]{" ","a".repeat(1501)}){try{MobileSupportPolicy.draft(item);throw new AssertionError();}catch(IllegalArgumentException expected){}}
        check(!MobileSupportPolicy.answered("",null));check(MobileSupportPolicy.answered("已处理",null));
        check(MobileSupportPolicy.hasNext(20));check(!MobileSupportPolicy.hasNext(19));
        System.out.println("Menu palette and support policy checks passed");
    }
}