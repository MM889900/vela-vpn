package cn.ios3.vela;
final class MobileSupportPolicy {
    private MobileSupportPolicy() {}
    static final int MAX_LENGTH=1500, PAGE_SIZE=20;
    static String draft(String input){
        String value=input==null?"":input.trim();
        if(value.isEmpty()||value.length()>MAX_LENGTH)throw new IllegalArgumentException("请输入 1–1500 字的问题描述");
        return value;
    }
    static boolean answered(String reply,String answeredAt){
        return (reply!=null&&!reply.trim().isEmpty())||(answeredAt!=null&&!answeredAt.isEmpty());
    }
    static boolean hasNext(int count){return count==PAGE_SIZE;}
}