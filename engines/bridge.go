package main
import "C"
import (
 "context"
 "os"
 "strconv"
 "sync"
 box "github.com/sagernet/sing-box"
 "github.com/sagernet/sing-box/include"
 "github.com/sagernet/sing-box/option"
 "github.com/sagernet/sing/common/json"
)
var lock sync.Mutex
var engine *box.Box
//export mobileStart
func mobileStart(config *C.char, fd C.int) C.int {
 lock.Lock(); defer lock.Unlock()
 if engine!=nil || fd<0{return 1}
 ctx:=include.Context(context.Background())
 options,err:=json.UnmarshalExtendedContext[option.Options](ctx,[]byte(C.GoString(config)))
 if err!=nil{return 2}
 os.Setenv("OLVU_TUN_FD",strconv.Itoa(int(fd)))
 defer os.Unsetenv("OLVU_TUN_FD")
 b,err:=box.New(box.Options{Context:ctx, Options:options})
 if err!=nil{return 3}
 if err=b.Start();err!=nil{b.Close();return 4}
 engine=b;return 0
}
//export mobileStop
func mobileStop(){lock.Lock();defer lock.Unlock();if engine!=nil{engine.Close();engine=nil}}
func main(){}
