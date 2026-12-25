// Blocks Beyond the Stars — switches the WebGL 2 browser player never turns on.
//
// Most of the look is gated by a global the C# side sets (0 = off). The graphics card skips a part that is off, but the
// shader compiler does not: it still has to translate it. In a WebGL 2 tab that translation is the wait before the first
// world (HLSL → GLSL → the browser → the driver's own compiler), and it grows much faster than the shader does.
// The browser offers Potato and Low only (PresetLimit), so what starts at Medium, or runs on desktop clients only, can
// never be on there. Such a global is declared through this macro: a plain uniform everywhere, a constant 0 on WebGL 2,
// where the compiler then drops the part.
//
// Only for a global that is 0 on Potato, on Low and on every client that is not desktop class. A WebGPU tab keeps the
// uniforms (SHADER_API_WEBGPU): its driver translates the full shader in milliseconds.
#ifndef BBTS_DESKTOP_SWITCH_INCLUDED
#define BBTS_DESKTOP_SWITCH_INCLUDED

#if defined(SHADER_API_GLES3)
#define BBTS_DESKTOP_SWITCH(type, name) static const type name = (type)0
#else
#define BBTS_DESKTOP_SWITCH(type, name) type name
#endif

// The same for what the block shader draws from Medium up on the desktop only. Its short version for Low, Potato and phones
// (BBTS_PLAIN_BLOCKS, GameLook.Near.cs) and both kinds of browser tab get the zeros built in.
#if defined(SHADER_API_GLES3) || defined(SHADER_API_WEBGPU) || defined(BBTS_PLAIN_BLOCKS)
#define BBTS_FINE_SWITCH(type, name) static const type name = (type)0
#else
#define BBTS_FINE_SWITCH(type, name) type name
#endif

#endif
