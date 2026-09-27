Shader "Hidden/SPZ/CryptomatteId" {
	Properties {
		_CryptoId ("Id", Float) = 0
		_CryptoMat ("Material", Float) = 0
		_CryptoAsset ("Asset", Float) = 0
	}
	SubShader {
		Tags { "RenderType"="Opaque" }
		Pass {
			ZWrite On
			ZTest LEqual
			Cull Back
			Blend Off
			Fog { Mode Off }
			Lighting Off
			CGPROGRAM
			#pragma target 3.5
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"
			float _CryptoId;
			float _CryptoMat;
			float _CryptoAsset;
			float4x4 _CryptoVP;
			struct v2f { float4 pos : SV_POSITION; };
			v2f vert(appdata_base v) {
				v2f o;
				o.pos = mul(_CryptoVP, mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1.0)));
				return o;
			}
			float4 frag(v2f i) : SV_Target {
				return float4(_CryptoId, _CryptoMat, _CryptoAsset, 1);
			}
			ENDCG
		}
	}
	Fallback Off
}
