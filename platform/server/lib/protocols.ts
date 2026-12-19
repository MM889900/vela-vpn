import {z} from "zod";
const port=z.number().int().min(1024).max(65535).refine(p=>p!==39851,"端口为内部统计服务保留");
export const policy=z.object({wg:z.boolean(),wgPort:port,vless:z.boolean(),vlessPort:port,ss:z.boolean(),ssPort:port}).strict().refine(p=>p.wg||p.vless||p.ss,"至少选择一种协议").refine(p=>new Set([p.wgPort,p.vlessPort,p.ssPort]).size===3,"端口不能重复");
const n=z.string().regex(/^\d{1,19}$/);
export const runtime=z.object({events:z.array(z.object({at:z.number().int().nonnegative(),state:z.enum(["waiting","apply","stats","core","idle","ok"]),revision:z.string().max(64)})).max(8).optional(),config:policy,revision:z.string().max(64),wgReady:z.boolean(),error:z.enum(["","apply","stats","core","idle","waiting"]),bytes:z.object({wg:n,vless:n,ss:n})});
export function aggregate(raw:string|null,incoming:z.infer<typeof runtime>){
 const values=JSON.parse(raw||'{}');
 for(const k of ["wg","vless","ss"] as const) values[k]=(BigInt(values[k]||0)+BigInt(incoming.bytes[k])).toString();
 return JSON.stringify(values)
}
