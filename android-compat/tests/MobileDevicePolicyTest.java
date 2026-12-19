package cn.ios3.vela;

import java.util.List;
import static cn.ios3.vela.MobileDevicePolicy.Action.*;

public final class MobileDevicePolicyTest {
    static final MobileDevicePolicy.Slot PC=new MobileDevicePolicy.Slot(1,"WIN-EXAMPLE",false);
    static final MobileDevicePolicy.Slot OLD=new MobileDevicePolicy.Slot(2,"Android-1234abcd",false);
    static final MobileDevicePolicy.Slot PAUSED_PHONE=new MobileDevicePolicy.Slot(3,"Android-0000aaaa",true);
    static void expect(boolean v,String name){if(!v)throw new AssertionError(name);}
    public static void main(String[] args){
        String fresh="Android-98765432";
        var rows=List.of(PC,OLD);
        expect(MobileDevicePolicy.resolve(rows,2,fresh,0,false).action==CHOOSE,"reinstall full quota prompts old phone");
        expect(MobileDevicePolicy.resolve(rows,2,fresh,2,false).id==2,"explicit mobile binding");
        expect(MobileDevicePolicy.resolve(rows,2,fresh,1,false).action==CHOOSE,"never bind PC automatically");
        expect(MobileDevicePolicy.resolve(rows,2,fresh,0,true).action==FULL,"never create over quota");
        expect(MobileDevicePolicy.resolve(List.of(PC),1,fresh,0,false).action==FULL,"full PC-only account");
        expect(MobileDevicePolicy.resolve(List.of(PC),2,fresh,0,false).action==CREATE,"free slot");
        expect(MobileDevicePolicy.resolve(rows,3,OLD.name,0,false).action==REUSE,"existing installation");
        expect(MobileDevicePolicy.resolve(rows,3,fresh,0,true).action==CREATE,"explicit new phone");
        expect(MobileDevicePolicy.resolve(List.of(PC,PAUSED_PHONE),2,fresh,3,false).action==PAUSED,"paused binding denied");
        expect(MobileDevicePolicy.candidates(List.of(PC,PAUSED_PHONE,OLD)).size()==1,"filter old phones");
        expect(MobileDevicePolicy.safeError("device/add",400,"已达到设备上限").contains("设备名额已满"),"quota explanation");
        expect(MobileDevicePolicy.safeError("desktop/profile",400,"privateKey=SECRET").equals("获取连接配置失败：HTTP 400"),"untrusted response not displayed");
        expect(MobileDevicePolicy.safeError("desktop/profile",400,"请检查字段 nodeId 的格式或长度").contains("nodeId"),"field validation");
        System.out.println("13 Android device-policy checks passed");
    }
}
