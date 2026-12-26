// Where a vertex stands, seen from the eye, and from there to the screen.
// The towns lie 2 km off the middle of the world. World coordinates are a tenth of a millimetre off there, and one matrix for
// view and projection turns that into 7 mm of depth on a phone with OpenGL: rings, number plates and short hair flicker.
float3 FromEye(float4 v)
{
 float4x4 m=unity_ObjectToWorld;
 return mul((float3x3)m,v.xyz)+(m._m03_m13_m23-_WorldSpaceCameraPos);
}
float4 ToScreen(float3 fromEye){return mul(UNITY_MATRIX_P,float4(mul((float3x3)UNITY_MATRIX_V,fromEye),1));}
