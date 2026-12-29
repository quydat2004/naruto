"""Blender 5.2. Assemble the 30 fps Unity -villageVideo frames without retiming."""
import bpy
from pathlib import Path

root = Path(__file__).resolve().parents[2]
files = [root / "Logs/VillageFrames" / f"{frame:03d}.jpg" for frame in range(240)]
for path in files:
    if not path.is_file():
        raise FileNotFoundError(path)

scene = bpy.context.scene
scene.render.resolution_x, scene.render.resolution_y = 1280, 720
scene.render.resolution_percentage = 100
scene.render.fps, scene.render.fps_base = 30, 1
scene.frame_start, scene.frame_end = 1, len(files)
scene.render.use_sequencer = True
scene.view_settings.view_transform = "Standard"
strip = scene.sequence_editor_create().strips.new_image("Konoha", str(files[0]), 1, 1)
for path in files[1:]:
    strip.elements.append(path.name)
strip.frame_final_duration = len(files)
scene.render.image_settings.media_type = "VIDEO"
scene.render.image_settings.file_format = "FFMPEG"
scene.render.ffmpeg.format = "MPEG4"
scene.render.ffmpeg.codec = "H264"
scene.render.ffmpeg.audio_codec = "NONE"
scene.render.ffmpeg.constant_rate_factor = "HIGH"
scene.render.filepath = str(root / "Docs/VillageLife/Konoha.mp4")
bpy.ops.render.render(animation=True)
