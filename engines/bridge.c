#include <jni.h>
#include "_cgo_export.h"
JNIEXPORT jint JNICALL Java_cn_ios3_vela_OlvuVpn_startCore(JNIEnv *e,jclass c,jstring s,jint fd) {
 const char *p=(*e)->GetStringUTFChars(e,s,0);
 if(!p)return 5;
 int r=mobileStart((char*)p,fd);
 (*e)->ReleaseStringUTFChars(e,s,p);
 return r;
}
JNIEXPORT void JNICALL Java_cn_ios3_vela_OlvuVpn_stopCore(JNIEnv *e,jclass c){mobileStop();}
