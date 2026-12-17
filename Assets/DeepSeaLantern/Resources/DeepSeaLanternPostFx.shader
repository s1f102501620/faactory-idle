// 深海ランタン — 画面全体のポストプロセス（Built-in レンダーパイプラインの OnRenderImage 用）
// ブルーム（光のにじみ）・画面のゆれ・色収差・彩度・フラッシュ・周辺の脈動。
// 海の場面だけを描くカメラにかけ、右のパネル（Overlay の Canvas）にはかからない。
Shader "Hidden/DeepSeaLantern/PostFx"
{
    Properties
    {
        _MainTex ("", 2D) = "white" {}
        _BloomTex ("", 2D) = "black" {}
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    sampler2D _MainTex; float4 _MainTex_TexelSize;
    sampler2D _BloomTex;
    float4 _Bloom;   // x しきい値, y ひざ, z 強さ
    float4 _Rect;    // 場面の四角（画面の uv、左下原点）xmin ymin xmax ymax
    float4 _Shake;   // xy ゆれ（uv）, z 色収差, w 周辺の暗さ
    float4 _Flash;   // rgb 色, a 量
    float _Sat;      // 彩度（0 = そのまま）

    float InRect(float2 uv)
    {
        float2 a = step(_Rect.xy, uv) * step(uv, _Rect.zw);
        return a.x * a.y;
    }
    // _MainTex がカメラの元画像のとき、D3D では上下が逆のことがある
    float2 ScreenUv(float2 uv)
    {
    #if UNITY_UV_STARTS_AT_TOP
        if (_MainTex_TexelSize.y < 0) uv.y = 1 - uv.y;
    #endif
        return uv;
    }
    half3 Box4(float2 uv, float2 t)
    {
        float4 d = t.xyxy * float4(-1, -1, 1, 1);
        half3 s = tex2D(_MainTex, uv + d.xy).rgb + tex2D(_MainTex, uv + d.zy).rgb
                + tex2D(_MainTex, uv + d.xw).rgb + tex2D(_MainTex, uv + d.zw).rgb;
        return s * 0.25h;
    }
    half3 Prefilter(half3 c)
    {
        half br = max(c.r, max(c.g, c.b));
        half soft = clamp(br - _Bloom.x + _Bloom.y, 0, 2 * _Bloom.y);
        soft = soft * soft / (4 * _Bloom.y + 1e-4);
        half k = max(soft, br - _Bloom.x) / max(br, 1e-4);
        return c * k;
    }

    half4 FragPrefilter(v2f_img i) : SV_Target
    {
        half3 c = Box4(i.uv, _MainTex_TexelSize.xy);
        return half4(Prefilter(c) * InRect(ScreenUv(i.uv)), 1);
    }
    half4 FragDown(v2f_img i) : SV_Target
    {
        return half4(Box4(i.uv, _MainTex_TexelSize.xy), 1);
    }
    half4 FragUp(v2f_img i) : SV_Target
    {
        return half4(Box4(i.uv, _MainTex_TexelSize.xy * 0.5), 1);
    }
    half4 FragComposite(v2f_img i) : SV_Target
    {
        float2 suv = ScreenUv(i.uv);
        float m = InRect(suv);
        float2 uv = i.uv + _Shake.xy * m;
        float2 ctr = (_Rect.xy + _Rect.zw) * 0.5;
        float2 dir = (suv - ctr) * _Shake.z * m;
        half3 col;
        col.r = tex2D(_MainTex, uv + dir).r;
        col.g = tex2D(_MainTex, uv).g;
        col.b = tex2D(_MainTex, uv - dir).b;
        col += tex2D(_BloomTex, i.uv).rgb * _Bloom.z; // ブルームは元画像と同じ向きで作っている
        half lum = dot(col, half3(0.299, 0.587, 0.114));
        col = lerp(lum.xxx, col, 1 + _Sat * m);
        float2 half_ = max((_Rect.zw - _Rect.xy) * 0.5, 1e-3);
        float d = length((suv - ctr) / half_);
        col *= 1 - _Shake.w * smoothstep(0.55, 1.35, d) * m;
        col += _Flash.rgb * _Flash.a * m;
        return half4(col, 1);
    }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragPrefilter
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragDown
            ENDCG }
        Pass { Blend One One
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragUp
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragComposite
            ENDCG }
    }
    Fallback Off
}
