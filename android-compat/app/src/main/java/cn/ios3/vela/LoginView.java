package cn.ios3.vela;

import android.content.Intent;
import android.content.res.ColorStateList;
import android.graphics.Canvas;
import android.graphics.Paint;
import android.graphics.Path;
import android.graphics.drawable.Drawable;
import android.graphics.drawable.GradientDrawable;
import android.graphics.drawable.RippleDrawable;
import android.graphics.drawable.StateListDrawable;
import android.net.Uri;
import android.text.InputType;
import android.text.TextUtils;
import android.text.method.PasswordTransformationMethod;
import android.view.Gravity;
import android.view.View;
import android.view.inputmethod.EditorInfo;
import android.widget.Button;
import android.widget.EditText;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.TextView;

import static cn.ios3.vela.MainActivity.*;

/** Sign-in only. The authenticated screens, platform URL and API flow are unchanged. */
final class LoginView extends LinearLayout {
    private static final int BORDER=0xffcbd4e2, FIELD=0xfff8fafc, SUBTLE=0xff747f90, ERROR=0xffb42318;
    private final MainActivity activity;
    private final LinearLayout content;
    final EditText email, password;
    final Button submit;
    private final TextView notice, register, forgot;
    private final LinearLayout emailFrame, passwordFrame;
    private final Eye eye;
    private boolean revealing, invalidEmail, invalidPassword, waiting;

    LoginView(MainActivity a) {
        super(a);activity=a;
        setOrientation(VERTICAL);setGravity(Gravity.CENTER_HORIZONTAL);
        setPadding(0,0,0,0);setFocusableInTouchMode(true);
        content=new LinearLayout(a);content.setOrientation(VERTICAL);
        content.setPadding(dp(5),0,dp(5),dp(18));
        addView(content,new LayoutParams(-1,-2));

        // One brand lockup, with deliberate space before the form.
        LinearLayout brand=new LinearLayout(a);brand.setOrientation(HORIZONTAL);
        brand.setGravity(Gravity.CENTER);
        LayoutParams brandLp=new LayoutParams(-1,-2);
        boolean compact=a.getResources().getConfiguration().screenHeightDp<650;
        brandLp.setMargins(0,dp(compact?32:54),0,dp(compact?30:48));content.addView(brand,brandLp);
        ImageView mark=new ImageView(a);mark.setImageResource(R.drawable.olvu_mark);
        mark.setScaleType(ImageView.ScaleType.FIT_CENTER);
        mark.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);
        brand.addView(mark,new LayoutParams(dp(46),dp(46)));
        TextView word=text("OLVU",34,INK,true);word.setLetterSpacing(0.03f);
        word.setPadding(dp(12),0,0,0);brand.addView(word,new LayoutParams(-2,-2));

        TextView heading=text("欢迎回来",30,INK,true);
        if(android.os.Build.VERSION.SDK_INT>=28)heading.setAccessibilityHeading(true);
        LayoutParams headingLp=new LayoutParams(-1,-2);headingLp.bottomMargin=dp(30);
        content.addView(heading,headingLp);

        TextView emailLabel=label("邮箱地址");
        emailFrame=fieldFrame();email=new EditText(a);
        email.setId(View.generateViewId());emailLabel.setLabelFor(email.getId());
        configure(email,"请输入邮箱地址",InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_VARIATION_EMAIL_ADDRESS);
        email.setAutofillHints(View.AUTOFILL_HINT_EMAIL_ADDRESS);email.setImeOptions(EditorInfo.IME_ACTION_NEXT);
        addIcon(emailFrame,"mail");emailFrame.addView(email,new LayoutParams(0,-2,1f));
        emailFrame.setOnClickListener(v->{email.requestFocus();openKeyboard(email);});

        TextView passwordLabel=label("密码");
        passwordFrame=fieldFrame();((LayoutParams)passwordFrame.getLayoutParams()).bottomMargin=dp(3);password=new EditText(a);
        password.setId(View.generateViewId());passwordLabel.setLabelFor(password.getId());
        configure(password,"请输入密码",InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_VARIATION_PASSWORD);
        password.setAutofillHints(View.AUTOFILL_HINT_PASSWORD);password.setSaveEnabled(false);
        password.setTransformationMethod(PasswordTransformationMethod.getInstance());
        password.setImeOptions(EditorInfo.IME_ACTION_DONE);
        addIcon(passwordFrame,"lock");passwordFrame.addView(password,new LayoutParams(0,-2,1f));
        passwordFrame.setOnClickListener(v->{password.requestFocus();openKeyboard(password);});
        eye=new Eye();eye.setContentDescription("显示密码");eye.setClickable(true);eye.setFocusable(true);
        eye.setBackground(new RippleDrawable(ColorStateList.valueOf(0x163157ce),null,a.shape(WHITE,10)));
        passwordFrame.addView(eye,new LayoutParams(dp(48),dp(52)));
        eye.setOnClickListener(v->togglePassword());

        email.setNextFocusForwardId(password.getId());email.setNextFocusDownId(password.getId());
        email.setOnEditorActionListener((v,action,event)->{
            if(action==EditorInfo.IME_ACTION_NEXT){password.requestFocus();return true;}return false;
        });
        password.setOnEditorActionListener((v,action,event)->{
            if(action==EditorInfo.IME_ACTION_DONE){if(!waiting)a.signIn();return true;}return false;
        });
        email.setOnFocusChangeListener((v,focus)->refreshFrames());
        password.setOnFocusChangeListener((v,focus)->refreshFrames());
        watch(email,true);watch(password,false);

        LinearLayout recovery=new LinearLayout(a);recovery.setGravity(Gravity.END);
        content.addView(recovery,new LayoutParams(-1,-2));
        forgot=link("忘记密码？",()->openAuth("forgot"));
        recovery.addView(forgot,new LayoutParams(-2,dp(46)));

        notice=text("",13,ERROR,false);notice.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        notice.setPadding(dp(12),dp(10),dp(12),dp(10));notice.setVisibility(GONE);
        LayoutParams noticeLp=new LayoutParams(-1,-2);noticeLp.bottomMargin=dp(12);content.addView(notice,noticeLp);

        submit=new Button(a);submit.setText("登录");submit.setTextColor(WHITE);
        submit.setTextSize(17);submit.setTypeface(SEMIBOLD);submit.setAllCaps(false);submit.setLetterSpacing(0.03f);
        submit.setMinimumHeight(dp(56));submit.setStateListAnimator(null);submit.setElevation(0);submit.setBackgroundTintList(null);
        submit.setPadding(dp(12),dp(14),dp(12),dp(14));submit.setBackground(buttonBackground());
        content.addView(submit,new LayoutParams(-1,-2));submit.setOnClickListener(v->a.signIn());

        LinearLayout signup=new LinearLayout(a);signup.setOrientation(HORIZONTAL);signup.setGravity(Gravity.CENTER);
        LayoutParams signupLp=new LayoutParams(-1,-2);signupLp.topMargin=dp(20);content.addView(signup,signupLp);
        TextView caption=text("还没有账号？",14,MUTED,false);
        signup.addView(caption,new LayoutParams(-2,-2));
        register=link("注册账号",()->openAuth("register"));signup.addView(register,new LayoutParams(-2,dp(48)));
        refreshFrames();
    }

    @Override protected void onMeasure(int widthSpec,int heightSpec) {
        if(content!=null && View.MeasureSpec.getMode(widthSpec)!=View.MeasureSpec.UNSPECIFIED){
            int width=Math.min(View.MeasureSpec.getSize(widthSpec),dp(420));
            if(content.getLayoutParams().width!=width)content.getLayoutParams().width=width;
        }
        super.onMeasure(widthSpec,heightSpec);
    }
    private int dp(int n){return activity.dp(n);}
    private TextView text(String value,int sp,int color,boolean strong){
        TextView v=new TextView(activity);v.setText(value);v.setTextSize(sp);v.setTextColor(color);
        v.setTypeface(strong?SEMIBOLD:REGULAR);v.setIncludeFontPadding(true);return v;
    }
    private TextView label(String value){
        TextView v=text(value,14,INK,true);
        LayoutParams lp=new LayoutParams(-1,-2);lp.setMargins(dp(2),0,0,dp(8));content.addView(v,lp);return v;
    }
    private LinearLayout fieldFrame(){
        LinearLayout row=new LinearLayout(activity);row.setOrientation(HORIZONTAL);row.setGravity(Gravity.CENTER_VERTICAL);
        row.setPadding(dp(14),0,dp(4),0);
        row.setMinimumHeight(dp(58));
        LayoutParams lp=new LayoutParams(-1,-2);lp.bottomMargin=dp(20);content.addView(row,lp);return row;
    }
    private void configure(EditText v,String hint,int type){
        v.setSingleLine(true);v.setInputType(type);v.setHint(hint);v.setTextSize(16);v.setTextColor(INK);
        v.setHintTextColor(SUBTLE);v.setTypeface(REGULAR);v.setBackground(null);
        v.setPadding(dp(12),dp(14),dp(9),dp(14));v.setMinHeight(dp(56));
        v.setGravity(Gravity.CENTER_VERTICAL);v.setSelectAllOnFocus(false);
    }
    private void watch(EditText input,boolean isEmail){
        input.addTextChangedListener(new android.text.TextWatcher(){
            public void beforeTextChanged(CharSequence s,int start,int count,int after){}
            public void onTextChanged(CharSequence s,int start,int before,int count){
                if(!waiting){
                    if(isEmail)invalidEmail=false;else invalidPassword=false;
                    setNotice("");refreshFrames();
                }
            }
            public void afterTextChanged(android.text.Editable e){}
        });
    }
    private void addIcon(LinearLayout frame,String kind){
        Glyph v=new Glyph(kind);v.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);
        frame.addView(v,new LayoutParams(dp(23),dp(23)));
    }
    private TextView link(String value,Runnable action){
        TextView t=text(value,14,BLUE,true);t.setGravity(Gravity.CENTER);
        t.setPadding(dp(8),0,dp(8),0);t.setMinimumHeight(dp(48));
        t.setBackground(new RippleDrawable(ColorStateList.valueOf(0x143157ce),null,activity.shape(WHITE,10)));
        t.setClickable(true);t.setFocusable(true);t.setOnClickListener(v->{if(!waiting)action.run();});return t;
    }
    private void openAuth(String mode){
        try{
            activity.startActivity(new Intent(Intent.ACTION_VIEW,Uri.parse("https://ios3.cn/auth?mode="+mode)));
        }catch(Exception e){setNotice("无法打开浏览器，请访问 ios3.cn");}
    }
    private void openKeyboard(EditText input){
        android.view.inputmethod.InputMethodManager ime=(android.view.inputmethod.InputMethodManager)activity.getSystemService(android.content.Context.INPUT_METHOD_SERVICE);
        if(ime!=null)ime.showSoftInput(input,android.view.inputmethod.InputMethodManager.SHOW_IMPLICIT);
    }
    void hideKeyboard(){
        android.view.inputmethod.InputMethodManager ime=(android.view.inputmethod.InputMethodManager)activity.getSystemService(android.content.Context.INPUT_METHOD_SERVICE);
        if(ime!=null)ime.hideSoftInputFromWindow(getWindowToken(),0);
        clearFocus();requestFocus();
    }
    private Drawable buttonBackground(){
        StateListDrawable states=new StateListDrawable();
        states.addState(new int[]{-android.R.attr.state_enabled},activity.shape(0xff9cb0e9,15));
        states.addState(new int[]{android.R.attr.state_pressed},activity.shape(0xff2546b2,15));
        states.addState(new int[]{},new RippleDrawable(ColorStateList.valueOf(0x24ffffff),activity.shape(BLUE,15),null));
        return states;
    }
    private void refreshFrames(){
        if(email==null||password==null)return;
        emailFrame.setBackground(fieldBackground(email.hasFocus(),invalidEmail));
        passwordFrame.setBackground(fieldBackground(password.hasFocus(),invalidPassword));
    }
    private GradientDrawable fieldBackground(boolean focused,boolean invalid){
        GradientDrawable d=activity.shape(focused?WHITE:FIELD,14);
        d.setStroke(dp(focused||invalid?2:1),invalid?ERROR:focused?BLUE:BORDER);return d;
    }
    void setNotice(String value){
        if(notice==null)return;
        boolean neutral="本机已退出".equals(value);
        boolean visible=value!=null&&!value.isEmpty()&&!"正在处理…".equals(value);
        notice.setText(visible?value:"");notice.setVisibility(visible?VISIBLE:GONE);
        if(visible){
            notice.setTextColor(neutral?MUTED:ERROR);
            notice.setBackground(activity.shape(neutral?FIELD:0xfffef3f2,10));
        }
    }
    boolean validateInput(){
        invalidEmail=TextUtils.isEmpty(email.getText().toString().trim())||
                !android.util.Patterns.EMAIL_ADDRESS.matcher(email.getText().toString().trim()).matches();
        invalidPassword=password.length()==0;
        refreshFrames();
        if(invalidEmail){setNotice("请输入有效的邮箱地址");email.requestFocus();openKeyboard(email);return false;}
        if(invalidPassword){setNotice("请输入密码");password.requestFocus();openKeyboard(password);return false;}
        setNotice("");return true;
    }
    void setBusy(boolean value){
        waiting=value;submit.setEnabled(!value);submit.setText(value?"正在登录…":"登录");
        email.setEnabled(!value);password.setEnabled(!value);forgot.setEnabled(!value);register.setEnabled(!value);eye.setEnabled(!value);
        if(value)hidePassword();
    }
    void hidePassword(){
        if(revealing){
            revealing=false;int selection=Math.max(0,password.getSelectionStart());
            password.setTransformationMethod(PasswordTransformationMethod.getInstance());password.setTypeface(REGULAR);
            password.setSelection(Math.min(selection,password.length()));eye.setContentDescription("显示密码");eye.invalidate();
        }
    }
    private void togglePassword(){
        if(waiting)return;
        if(revealing){hidePassword();return;}
        int selection=Math.max(0,password.getSelectionStart());revealing=true;
        password.setTransformationMethod(null);password.setTypeface(REGULAR);password.setSelection(Math.min(selection,password.length()));
        eye.setContentDescription("隐藏密码");eye.invalidate();
    }
    void clearPassword(){hidePassword();password.setText("");invalidPassword=false;invalidEmail=false;refreshFrames();}

    private class Glyph extends View {
        final String type;final Paint brush=new Paint(Paint.ANTI_ALIAS_FLAG);
        Glyph(String type){super(LoginView.this.activity);this.type=type;}
        @Override protected void onDraw(Canvas c){
            super.onDraw(c);
            float size=Math.min(getWidth(),getHeight());c.save();c.translate((getWidth()-size)/2f,(getHeight()-size)/2f);c.scale(size/24f,size/24f);
            brush.setStyle(Paint.Style.STROKE);brush.setStrokeWidth(1.55f);brush.setStrokeCap(Paint.Cap.ROUND);brush.setStrokeJoin(Paint.Join.ROUND);brush.setColor(SUBTLE);
            if("mail".equals(type)){
                c.drawRoundRect(3,5.5f,21,18.5f,2.6f,2.6f,brush);
                Path p=new Path();p.moveTo(4.5f,7);p.lineTo(12,13);p.lineTo(19.5f,7);c.drawPath(p,brush);
            }else{
                c.drawRoundRect(5,10,19,21,2.5f,2.5f,brush);
                c.drawArc(8,3,16,12,180,180,false,brush);c.drawLine(8,7.5f,8,10,brush);c.drawLine(16,7.5f,16,10,brush);
                c.drawCircle(12,15,0.8f,brush);c.drawLine(12,15.8f,12,17.4f,brush);
            }c.restore();
        }
    }
    private final class Eye extends View{
        final Paint brush=new Paint(Paint.ANTI_ALIAS_FLAG);
        Eye(){super(LoginView.this.activity);}
        @Override protected void onDraw(Canvas c){
            super.onDraw(c);float s=dp(23);c.save();c.translate((getWidth()-s)/2f,(getHeight()-s)/2f);c.scale(s/24f,s/24f);
            brush.setColor(SUBTLE);brush.setStyle(Paint.Style.STROKE);brush.setStrokeWidth(1.65f);brush.setStrokeCap(Paint.Cap.ROUND);brush.setStrokeJoin(Paint.Join.ROUND);
            Path path=new Path();path.moveTo(2.5f,12);path.cubicTo(7,4.5f,17,4.5f,21.5f,12);path.cubicTo(17,19.5f,7,19.5f,2.5f,12);path.close();
            c.drawPath(path,brush);c.drawCircle(12,12,3,brush);
            if(!revealing)c.drawLine(4,20,20,4,brush);c.restore();
        }
    }
}