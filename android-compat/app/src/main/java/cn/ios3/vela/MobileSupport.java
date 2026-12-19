package cn.ios3.vela;

import android.text.InputFilter;
import android.text.InputType;
import android.view.Gravity;
import android.view.View;
import android.widget.Button;
import android.widget.EditText;
import android.widget.LinearLayout;
import android.widget.TextView;
import org.json.JSONArray;
import org.json.JSONObject;

import static cn.ios3.vela.MainActivity.*;
import static cn.ios3.vela.MobileSupportPolicy.*;

/** Native user-facing help desk. No invented chat or online-agent status. */
final class MobileSupport {
    final MainActivity a;
    final LinearLayout page, history;
    final EditText draft;
    final Button send, refresh;
    final TextView formNotice;
    int currentPage=1;
    MobileSupport(MainActivity activity){
        a=activity;page=a.add(a.box,new LinearLayout(a));page.setOrientation(1);page.setPadding(0,0,0,0);
        a.section(page,"在线客服");
        LinearLayout form=a.card(page);
        TextView label=a.title(form,"提交问题",17);label.setTypeface(MEDIUM);
        TextView privacy=a.title(form,"请描述遇到的问题，勿填写密码、密钥或订阅链接。",13);privacy.setTextColor(MUTED);
        draft=new EditText(a);draft.setHint("请在这里描述问题…");draft.setInputType(InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_FLAG_MULTI_LINE|InputType.TYPE_TEXT_FLAG_CAP_SENTENCES);
        draft.setTextColor(INK);draft.setHintTextColor(MUTED);draft.setTextSize(15);draft.setGravity(Gravity.TOP|Gravity.START);
        draft.setPadding(a.dp(12),a.dp(12),a.dp(12),a.dp(12));draft.setMinLines(4);draft.setMaxLines(8);
        draft.setBackground(a.outline(0xfff8fafc,12,LINE));draft.setFilters(new InputFilter[]{new InputFilter.LengthFilter(MAX_LENGTH)});
        draft.setSaveEnabled(false);LinearLayout.LayoutParams lp=new LinearLayout.LayoutParams(-1,-2);lp.setMargins(a.dp(8),a.dp(5),a.dp(8),a.dp(8));form.addView(draft,lp);
        draft.setOnFocusChangeListener((v,focus)->draft.setBackground(a.outline(0xfff8fafc,12,focus?BLUE:LINE)));
        formNotice=a.title(form,"",13);formNotice.setVisibility(View.GONE);formNotice.setTextColor(MUTED);formNotice.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        send=a.button(form,"提交工单",this::submit);
        LinearLayout listHead=a.add(page,new LinearLayout(a));listHead.setOrientation(0);listHead.setGravity(Gravity.CENTER_VERTICAL);listHead.setPadding(a.dp(2),a.dp(12),a.dp(2),a.dp(2));
        TextView title=new TextView(a);title.setText("我的工单");title.setTextColor(INK);title.setTextSize(18);title.setTypeface(SEMIBOLD);listHead.addView(title,new LinearLayout.LayoutParams(0,-2,1));
        refresh=a.button(listHead,"刷新回复",()->load(currentPage));a.secondary(refresh);refresh.setTextColor(BLUE);refresh.setTextSize(13);
        refresh.setLayoutParams(new LinearLayout.LayoutParams(-2,a.dp(44)));
        history=a.add(page,new LinearLayout(a));history.setOrientation(1);history.setPadding(0,0,0,0);
    }
    void reset(){
        draft.setText("");formNotice.setText("");formNotice.setVisibility(View.GONE);history.removeAllViews();currentPage=1;
    }
    void setBusy(boolean busy){send.setEnabled(!busy);refresh.setEnabled(!busy);draft.setEnabled(!busy);}
    void formMessage(String text,boolean success){
        formNotice.setText(text);formNotice.setTextColor(success?STATUS_GREEN:MUTED);
        formNotice.setVisibility(text.isEmpty()?View.GONE:View.VISIBLE);
    }
    void open(){
        if(!a.signedIn||a.busy)return;
        a.screen("support");load(1);
    }
    void loading(){
        history.removeAllViews();TextView t=a.title(a.card(history),"正在加载工单…",14);t.setTextColor(MUTED);
    }
    void load(int target){
        if(a.busy||!a.signedIn)return;
        int requested=Math.max(1,target);loading();
        a.task(()->{
            try{
                JSONArray rows=a.requestArray("tickets/mine?page="+requested);
                a.ui(()->{if(a.signedIn&&"support".equals(a.page))draw(rows,requested);});
                a.note("");
            }catch(Exception ex){
                a.ui(()->{if(a.signedIn&&"support".equals(a.page)){
                    history.removeAllViews();LinearLayout failure=a.card(history);
                    a.title(failure,"工单加载失败，请检查网络后重试。",14).setTextColor(MUTED);
                    a.secondary(a.button(failure,"重新加载",()->load(requested)));
                }});throw ex;
            }
        });
    }
    void submit(){
        if(a.busy||!a.signedIn)return;
        final String text;
        try{text=MobileSupportPolicy.draft(draft.getText().toString());}catch(IllegalArgumentException e){formMessage(e.getMessage(),false);return;}
        android.view.inputmethod.InputMethodManager ime=(android.view.inputmethod.InputMethodManager)a.getSystemService(android.content.Context.INPUT_METHOD_SERVICE);
        if(ime!=null)ime.hideSoftInputFromWindow(draft.getWindowToken(),0);
        draft.clearFocus();formMessage("",false);
        a.task(()->{
            JSONObject result;
            try{result=a.request("tickets/create",new JSONObject().put("text",text));}
            catch(MainActivity.Refused e){a.ui(()->formMessage(e.getMessage(),false));throw e;}
            catch(Exception e){a.ui(()->formMessage("提交结果未确认，请先刷新工单记录，避免重复提交。",false));throw e;}
            if(value(result,"id").isEmpty()){
                a.ui(()->formMessage("提交结果未确认，请先刷新工单记录。",false));
                a.note("");return;
            }
            // Clear the draft only once the server confirms creation, never on an ambiguous failure.
            a.ui(()->{if(a.signedIn){draft.setText("");formMessage("工单已提交，请在下方查看客服回复。",true);}});
            try{
                JSONArray rows=a.requestArray("tickets/mine?page=1");
                a.ui(()->{if(a.signedIn&&"support".equals(a.page))draw(rows,1);});a.note("");
            }catch(Exception e){a.note("工单已提交，暂未刷新列表，请点击刷新回复。");}
        });
    }
    static String value(JSONObject o,String key){return o==null||o.isNull(key)?"":o.optString(key,"");}
    void draw(JSONArray rows,int loadedPage){
        currentPage=loadedPage;history.removeAllViews();
        if(rows.length()==0){
            LinearLayout empty=a.card(history);a.title(empty,loadedPage==1?"暂无工单":"本页暂无工单",15).setTextColor(MUTED);
        }
        for(int i=0;i<rows.length();i++){
            JSONObject ticket=rows.optJSONObject(i);if(ticket==null)continue;
            String reply=value(ticket,"reply"),answerDate=value(ticket,"answered");
            boolean answered=MobileSupportPolicy.answered(reply,answerDate);
            LinearLayout c=a.card(history);
            a.keyValue(c,a.deviceDate(ticket,"created"),answered?"已回复":"待回复",false);
            TextView question=a.title(c,value(ticket,"text"),15);question.setTextColor(INK);question.setTextIsSelectable(true);
            a.divider(c);
            TextView state=a.title(c,answered?"客服回复":"等待客服回复",12);state.setTextColor(answered?STATUS_GREEN:MUTED);state.setTypeface(MEDIUM);
            if(answered){
                if(!reply.isEmpty()){TextView content=a.title(c,reply,14);content.setTextIsSelectable(true);}
                if(!answerDate.isEmpty())a.title(c,a.deviceDate(ticket,"answered"),12).setTextColor(MUTED);
            }
        }
        if(loadedPage>1||hasNext(rows.length())){
            LinearLayout nav=a.add(history,new LinearLayout(a));nav.setOrientation(0);nav.setPadding(0,0,0,0);
            Button prev=a.button(nav,"上一页",()->load(loadedPage-1)),next=a.button(nav,"下一页",()->load(loadedPage+1));
            for(Button b:new Button[]{prev,next}){a.secondary(b);LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(0,-2,1);p.setMargins(a.dp(3),0,a.dp(3),0);b.setLayoutParams(p);}
            prev.setEnabled(loadedPage>1);next.setEnabled(hasNext(rows.length()));
        }
    }
}