import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { mkdtemp, rm, writeFile } from "node:fs/promises";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { randomUUID, randomBytes } from "node:crypto";
import { DatabaseSync } from "node:sqlite";
import { PrismaClient } from "@prisma/client";
import { bepusdtSign } from "../server/lib/bepusdt-sign.ts";
const dbUrl = new URL(process.env.DATABASE_URL);
assert.ok(dbUrl.pathname.startsWith("/check_") && ["localhost","127.0.0.1"].includes(dbUrl.hostname), "isolated test DB only");
const db=new PrismaClient(), bin=process.argv[2];
assert.ok(bin,"provide pinned BEpusdt binary");
const dir=await mkdtemp(join(tmpdir(),"olvu-be-e2e-"));
const dbFile=join(dir,"be.db"), site="http://127.0.0.1:3019", root=site+"/api/";
const wait=ms=>new Promise(r=>setTimeout(r,ms));
const be=spawn(bin,["start","--sqlite",dbFile,"--log",dir,"--listen","127.0.0.1:18081"],{stdio:"ignore"});
// Loopback route substitution only in test process. No production gateway or external callbacks.
const preload=join(dir,"local-fetch.mjs");
await writeFile(preload,`if (!new URL(process.env.DATABASE_URL).pathname.startsWith("/check_") || process.env.SITE_URL !== "${site}") throw Error("test only"); const original=globalThis.fetch; globalThis.fetch=(url,opts)=>original(String(url).replace(/^http:\\/\\/bepusdt:8080(?=\\/)/,"http://127.0.0.1:18081"),opts);`);
const app=spawn(process.execPath,["--import",preload,".output/server/index.mjs"],{env:{...process.env,SITE_URL:site,NITRO_HOST:"127.0.0.1",NITRO_PORT:"3019",OLVU_BEPUSDT_ENABLED:"true",DEV_MAIL:"true",NOW_API_KEY:"",NOW_IPN_SECRET:""},stdio:"ignore"});
const jar={};
async function call(path,body,who="",expected=200) {
 const r=await fetch(root+path,{method:body===undefined?"GET":"POST",headers:{Origin:site,"Content-Type":"application/json",Cookie:jar[who]||""},body:body===undefined?undefined:JSON.stringify(body)});
 const text=await r.text(); assert.equal(r.status,expected,path+" "+r.status+" "+text.slice(0,200));
 if(r.headers.getSetCookie().length) jar[who]=r.headers.getSetCookie().map(x=>x.split(";")[0]).join("; ");
 return r.headers.get("content-type")?.includes("application/json")?JSON.parse(text):text;
}
try {
 for(let i=0;i<100;i++){try{const r=await fetch(root+"public");if(r.ok)break;}catch{}await wait(150)}
 const email=process.env.ADMIN_EMAIL,password=process.env.ADMIN_PASSWORD;
 const admin=await db.member.findUniqueOrThrow({where:{email}});
 const buyer="bepay-"+randomBytes(5).toString("hex")+"@example.invalid";
 await db.member.create({data:{email:buyer,digest:admin.digest,verified:new Date(),inviteCode:randomBytes(9).toString("hex")}});
 await call("auth/login",{email,password},"admin");
 await call("auth/login",{email:buyer,password},"buyer");
 await call("admin/bepusdt-status",undefined,"buyer",403);
 assert.equal((await call("public")).methods.length,0);
 await call("admin/bepusdt-setup",{},"admin");
 const sql=new DatabaseSync(dbFile);
 sql.exec("PRAGMA busy_timeout=8000; INSERT INTO bep_rate (rate,fiat,crypto,raw_rate,syntax,created_at,updated_at) VALUES ('7','CNY','USDT',7,'',datetime('now'),datetime('now'))");
 const key=sql.prepare("SELECT v FROM bep_conf WHERE k='api_auth_token'").get().v;
 const data=await call("admin/bepusdt-status",undefined,"admin");assert.equal(data.configured,true);assert.ok(data.rate);
 const catalog=await call("public");
 const plan=catalog.plans[0];
 let totalQuota=0;
 for(const [chain,address] of [["usdt.trc20","TJRabPrwbZy45sbavfcjinPJC18kjpRTv8"],["usdt.bep20","0x0000000000000000000000000000000000000001"]]){
  await call("admin/bepusdt-method",{chain,live:true},"admin",400); // no wallet
  await call("admin/bepusdt-wallet-add",{chain,address},"admin");
  await call("admin/bepusdt-method",{chain,live:true},"admin");
  const methods=(await call("public")).methods;
  const method=methods.find(x=>x.kind===chain);assert.ok(method);
  const request={planId:plan.id,months:1,channel:"USDT",epayId:method.id,requestId:randomUUID()};
  const sale=await call("order",request,"buyer");assert.equal(sale.payUrl,address);
  assert.ok(sale.remoteId.startsWith("be:"+chain+":"));
  assert.equal((await call("order",request,"buyer")).id,sale.id);
  const trade=sale.remoteId.split(":").at(-1);
  const h=randomBytes(32).toString("hex");
  const body={trade_id:trade,order_id:sale.id,amount:sale.totalFen/100,actual_amount:String(sale.cryptoAmount),token:address,block_transaction_id:h,status:2};
  await call("payment/bepusdt",{...body,signature:"0".repeat(32)},"",401);
  const signed={...body,signature:bepusdtSign(body,key)};
  await call("payment/bepusdt",signed,"",409); // waiting gateway order
  // Simulated block confirmation in the isolated gateway SQLite, NOT an actual on-chain transfer.
  sql.prepare("UPDATE bep_order SET status=2, ref_hash=?, ref_block_num=0, confirmed_at=datetime('now') WHERE trade_id=?").run(h,trade);
  await call("payment/bepusdt",signed,"",409); // manual mark paid without block number
  sql.prepare("UPDATE bep_order SET ref_block_num=12345 WHERE trade_id=?").run(trade);
  const wrong={...body,amount:1};
  await call("payment/bepusdt",{...wrong,signature:bepusdtSign(wrong,key)},"",409);
  // Stop taking new orders; previous gateway invoice must settle via archived merchant profile.
  await call("admin/bepusdt-method",{chain,live:false},"admin");
  assert.equal((await call("public")).methods.some(x=>x.kind===chain),false);
  const replies=await Promise.all([call("payment/bepusdt",signed),call("payment/bepusdt",signed),call("payment/bepusdt",signed)]);
  assert.ok(replies.every(r=>r==="success"));
  totalQuota+=plan.gib*1073741824;
  const user=await call("user",undefined,"buyer");
  assert.equal(user.access.quota,String(totalQuota));
  assert.equal(await db.receipt.count({where:{saleId:sale.id}}),1);
  assert.equal((await db.sale.findUnique({where:{id:sale.id}})).state,"PAID");
  console.log("PASS "+chain+" full OLVU admin -> customer payment -> verified callback -> automatic access -> duplicate callback -> archived profile");
 }
 sql.close();
} finally {
 app.kill();be.kill();await db.$disconnect();await wait(300);await rm(dir,{recursive:true,force:true});
}
