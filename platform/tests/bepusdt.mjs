import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { mkdtemp, rm } from "node:fs/promises";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { bepusdtSign, confirmedBeOrder } from "../server/lib/bepusdt-sign.ts";
import { createHash } from "node:crypto";
import { DatabaseSync } from "node:sqlite";
const token = "TEST";
assert.equal(bepusdtSign({ b: "two", a: 28.88, signature: "ignore", empty: "" }, token), createHash("md5").update("a=28.88&b=twoTEST").digest("hex"));
const bin = process.argv[2];
if (!bin) { console.log("signature test passed (provide pinned binary for gateway integration test)"); process.exit(0); }
const dir = await mkdtemp(join(tmpdir(), "olvu-be-test-"));
const proc = spawn(bin, ["start", "--sqlite", join(dir,"test.db"), "--log", dir, "--listen", "127.0.0.1:18081"], { stdio: "ignore" });
const root = "http://127.0.0.1:18081";
const wait = ms => new Promise(r=>setTimeout(r,ms));
try {
  let init;
  for (let i=0;i<50;i++) { try { init=await fetch(root); break; } catch { await wait(200); } }
  assert.equal(init?.status,200);
  const html=await init.text();
  const field = n => html.match(new RegExp('id="'+n+'">([^<]+)</div>'))?.[1]?.trim();
  const secure=field("secure"), username=field("username"), password=field("password"), apiToken=field("token");
  assert.ok(secure && username && password && apiToken);
  const route=await fetch(root+secure,{redirect:"manual"}), cookie=(route.headers.get("set-cookie")||"").match(/(?:^|,\s*)(session=[^;,\s]+)/)?.[1];
  assert.equal(route.status,302); assert.ok(cookie);
  const req=async(path,body,headers={})=>{const r=await fetch(root+path,{method:"POST",headers:{"content-type":"application/json",...headers},body:JSON.stringify(body)});return r.json()};
  let res=await req("/api/auth/login",{username,password},{cookie});
  assert.equal(res.code,200);const auth={cookie,Authorization:res.data.token};
  const admin=async (path,body)=>{const r=await req(path,body,auth);assert.equal(r.code,200,JSON.stringify({path,code:r.code,msg:r.msg}));return r};
  assert.equal((await admin("/api/conf/get",{key:"api_auth_token"})).data.value,apiToken);
  await admin("/api/conf/set",{key:"payment_match_mode",value:"classic"});
  const sql = new DatabaseSync(join(dir,"test.db"));
  sql.exec("PRAGMA busy_timeout=8000; INSERT INTO bep_rate (rate,fiat,crypto,raw_rate,syntax,created_at,updated_at) VALUES ('7','CNY','USDT',7,'',datetime('now'),datetime('now'))");
  sql.close();
  for (const [chain,address] of [["usdt.trc20","TJRabPrwbZy45sbavfcjinPJC18kjpRTv8"],["usdt.bep20","0x0000000000000000000000000000000000000001"]]) {
    await admin("/api/wallet/add",{name:"isolated test",address,trade_type:chain});
    const wallets=await admin("/api/wallet/list",{page:1,size:100,sort:"desc",trade_type:chain});assert.equal(wallets.data[0].address,address);
    const fields={order_id:"test-"+chain,amount:19,fiat:"CNY",trade_type:chain,name:"OLVU test",notify_url:"https://example.com/notify",redirect_url:"https://example.com/return",timeout:1800,rate:"7.0"};
    const invoice=await req("/api/v1/order/create-transaction",{...fields,signature:bepusdtSign(fields,apiToken)});
    assert.equal(invoice.status_code,200,JSON.stringify(invoice)); assert.equal(invoice.data.trade_type,chain);assert.equal(invoice.data.token,address);assert.equal(invoice.data.order_id,fields.order_id);assert.equal(invoice.data.status,1);
    const orders=await admin("/api/order/list",{page:1,size:100,sort:"desc",trade_id:invoice.data.trade_id});
    assert.equal(orders.data[0].order_id,fields.order_id);assert.equal(orders.data[0].status,1);assert.equal(orders.data[0].ref_block_num,0);
    const expected={saleId:fields.order_id,tradeId:invoice.data.trade_id,chain,hash:"a".repeat(64),token:address,fen:1900,amount:invoice.data.actual_amount};
    assert.equal(confirmedBeOrder(orders.data[0],expected),false);
    const confirmed={...orders.data[0],status:2,confirmed_at:"2026-12-23",ref_block_num:12345,ref_hash:expected.hash};
    assert.equal(confirmedBeOrder(confirmed,expected),true);
    for (const invalid of [{ref_block_num:0},{status:1},{trade_type:"usdt.erc20"},{money:"18"},{amount:"0.01"},{address:"wrong"},{ref_hash:"b".repeat(64)},{order_id:"other"},{address_locked:true}]) assert.equal(confirmedBeOrder({...confirmed,...invalid},expected),false);
    const bad=await req("/api/v1/order/create-transaction",{...fields,signature:"00000000000000000000000000000000"});assert.notEqual(bad.status_code,200);
    await admin("/api/wallet/mod",{id:wallets.data[0].id,status:0});
    console.log(chain+" wallet, signed invoice, order lookup, invalid signature, disable: passed");
  }
} finally { proc.kill(); await new Promise(r=>proc.once("exit",r)); await rm(dir,{recursive:true,force:true}); }
