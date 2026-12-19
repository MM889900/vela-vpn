package cn.ios3.vela;

/** One restrained accent per menu category; other screen icons keep the existing brand blue. */
final class MenuPalette {
    private MenuPalette() {}
    static int foreground(String type,boolean colorful) {
        if(!colorful)return 0xff3157ce;
        switch(type){
            case "routes":return 0xff176a99;
            case "renew":return 0xff137650;
            case "orders":return 0xff9b5812;
            case "devices":return 0xff6c4fc4;
            case "support":return 0xffaa3e5a;
            case "settings":return 0xff53677d;
            default:return 0xff3157ce;
        }
    }
    static int background(String type,boolean colorful) {
        if(!colorful)return 0xffedf2ff;
        switch(type){
            case "routes":return 0xffe8f4fc;
            case "renew":return 0xffe5f5ec;
            case "orders":return 0xfffff1dc;
            case "devices":return 0xfff1ebfc;
            case "support":return 0xfffcecef;
            case "settings":return 0xffedf1f5;
            default:return 0xffe8eeff;
        }
    }
}