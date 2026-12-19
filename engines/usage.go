package main
import (
 "context"
 "time"
 "encoding/json"
 "os"
 "google.golang.org/grpc"
 "google.golang.org/grpc/credentials/insecure"
 api "github.com/sagernet/sing-box/experimental/v2rayapi"
)
func main(){
 ctx,cancel:=context.WithTimeout(context.Background(),3*time.Second);defer cancel()
 conn,err:=grpc.NewClient("127.0.0.1:39851",grpc.WithTransportCredentials(insecure.NewCredentials()))
 if err!=nil{os.Exit(1)};defer conn.Close()
 var reply api.QueryStatsResponse
 err=conn.Invoke(ctx,"/v2ray.core.app.stats.command.StatsService/QueryStats",&api.QueryStatsRequest{},&reply)
 if err!=nil{os.Exit(2)}
 result:=map[string]int64{}
 for _,stat:=range reply.Stat{result[stat.Name]=stat.Value}
 json.NewEncoder(os.Stdout).Encode(result)
}
