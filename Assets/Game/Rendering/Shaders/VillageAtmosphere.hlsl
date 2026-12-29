#ifndef VILLAGE_ATMOSPHERE_INCLUDED
#define VILLAGE_ATMOSPHERE_INCLUDED

// x = cloud opacity, y = wetness, z = low mist, w = suspended dust
float4 _VillageWeather;
TEXTURE2D(_VillageNoise);
SAMPLER(sampler_VillageNoise);

half VillageCloud(float3 p, half3 sun)
{
    // Project onto one plane so cloud shadows meet across roofs, walls and roads.
    float2 plane = p.xz - sun.xz * (p.y / max(.28h, sun.y));
    float2 uv = plane * .011 + float2(-.006, .002) * _Time.y;
    half value = SAMPLE_TEXTURE2D(_VillageNoise, sampler_VillageNoise, uv).r;
    return smoothstep(.42h, .61h, value) * _VillageWeather.x;
}

half3 VillageSun(half cover)
{
    return 1.0h - half3(.73h,.56h,.32h) * cover;
}

half3 VillageAir(half3 rgb, float3 p, half fog)
{
    float3 ray = p - _WorldSpaceCameraPos;
    float dist = max(length(ray), .01);
    half horizon = saturate(1.0 - abs(ray.y) / dist * 1.75);
    // Keep foreground (0..18m) razor-sharp, gently build Genshin aerial perspective across distant roofs & Hokage Cliff!
    half density = .20h + .15h * horizon + .32h * _VillageWeather.z;
    half scatter = density * (1.0h - exp2(-max(0.0, dist - 14.0) * .0125));
    half3 haze = unity_FogColor.rgb * lerp(half3(.68h,.82h,1.02h),half3(1.08h,.94h,.80h),_VillageWeather.w);
    // Luminous golden Genshin Mie sun-haze scattering wrapping distant silhouettes toward the sun
    half facing = saturate(dot(ray / dist, _MainLightPosition.xyz));
    half glare = facing * facing;
    half sunShaft = (glare * glare * .24h + glare * .07h) * (1.0h - _VillageWeather.y * .85h);
    haze += _MainLightColor.rgb * half3(1.08h, .94h, .74h) * sunShaft;
    return MixFog(lerp(rgb,haze,scatter),fog);
}
#endif
