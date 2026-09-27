Shader "Hidden/SPZ/CryptomatteId" {
	SubShader {
		Tags { "RenderType"="Opaque" }
		Pass {
			ZWrite On
			ZTest LEqual
			Cull Back
			Blend Off
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include "UnityCG.cginc"
			float _CryptoId;
			float _CryptoMat;
			float _CryptoAsset;
			struct v2f { float4 pos : SV_POSITION; };
			v2f vert(appdata_base v) {
				v2f o;
				o.pos = UnityObjectToClipPos(v.vertex);
				return o;
			}
			float4 frag(v2f i) : SV_Target {
				return float4(_CryptoId, _CryptoMat, _CryptoAsset, 1);
			}
			ENDCG
		}
	}
}
