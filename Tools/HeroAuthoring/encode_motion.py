"""Encode captured camera frames with Blender's video sequencer, without re-timing them."""
from pathlib import Path
import sys
import bpy

args = sys.argv[sys.argv.index("--")+1:]
label = args[0]
folder = Path(__file__).resolve().parents[2] / "Docs" / (args[1] if len(args) > 1 else "ActionQA")
skills = "--skills" in args
files = ([folder / label / f"frame_{f:04d}.png" for f in range(112)] if skills else
         [folder / label / f"{f:03d}.jpg" for f in range(0,540,2)])
assert all(path.exists() for path in files)
scene = bpy.context.scene
scene.render.resolution_x,scene.render.resolution_y = (1280,720) if skills else (960,540)
scene.render.resolution_percentage = 100
scene.render.fps = 30
scene.render.fps_base = 1
scene.frame_start,scene.frame_end = 1,len(files)
scene.view_settings.view_transform = 'Standard'
scene.render.use_sequencer = True
seq = scene.sequence_editor_create()
strip = seq.strips.new_image("Win64", str(files[0]), 1, 1)
for path in files[1:]:
    strip.elements.append(path.name)
strip.frame_final_duration = len(files)
if hasattr(scene.render.image_settings, 'media_type'):
    scene.render.image_settings.media_type = 'VIDEO'
scene.render.image_settings.file_format = 'FFMPEG'
scene.render.ffmpeg.format = 'MPEG4'
scene.render.ffmpeg.codec = 'H264'
scene.render.ffmpeg.audio_codec = 'NONE'
scene.render.ffmpeg.gopsize = 6
scene.render.ffmpeg.constant_rate_factor = 'HIGH'
scene.render.ffmpeg.ffmpeg_preset = 'REALTIME'
scene.render.filepath = str(folder / (label+('_Skills' if skills else '')+'.mp4'))
bpy.ops.render.render(animation=True)
