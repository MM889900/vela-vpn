import {z} from "zod";
const port=z.number().int().min(1024).max(65535).refine(p=>p!==39851,"端口为内部统计服务保留");
// WireGuard is removed: only VLESS/Shadowsocks can be enabled. Legacy
// wg/wgPort fields from old agents/policies are still accepted on input and
// normalized to wg:false (wgPort kept as a compat field so an old agent
// applying a new policy does not crash its proxy core), but they can never
// turn WireGuard back on.
export const policy=z.object({wg:z.boolean().optional(),wgPort:port.optional(),vless:z.boolean(),vlessPort:port,ss:z.boolean(),ssPort:port}).strict()
 .refine(p=>p.vless||p.ss,"至少选择一种协议")
 .refine(p=>new Set([p.wgPort??51888,p.vlessPort,p.ssPort]).size===3,"端口不能重复")
 .transform(p=>({wg:false as const,wgPort:p.wgPort??51888,vless:p.vless,vlessPort:p.vlessPort,ss:p.ss,ssPort:p.ssPort}));
const n=z.string().regex(/^\d{1,19}$/);
export const runtime=z.object({events:z.array(z.object({at:z.number().int().nonnegative(),state:z.enum(["waiting","apply","stats","core","idle","ok"]),revision:z.string().max(64)})).max(8).optional(),config:policy,revision:z.string().max(64),wgReady:z.boolean().optional().default(false),error:z.enum(["","apply","stats","core","idle","waiting"]),bytes:z.object({wg:n.optional().default("0"),vless:n,ss:n})});
export function aggregate(raw:string|null,incoming:z.infer<typeof runtime>){
 const values=JSON.parse(raw||'{}');
 for(const k of ["vless","ss"] as const) values[k]=(BigInt(values[k]||0)+BigInt(incoming.bytes[k])).toString();
 return JSON.stringify(values)
}
