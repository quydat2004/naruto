"""Encode the Unity -sealqa -sealvideo frames at quarter speed in Blender 5.2."""
from pathlib import Path
import bpy

root = Path(__file__).resolve().parents[2]
images = root / 'Logs/SealFrames'
output = root / 'Docs/HandSeals'
output.mkdir(parents=True,exist_ok=True)
scene = bpy.context.scene
scene.render.resolution_x, scene.render.resolution_y = 1920,1080
scene.render.resolution_percentage = 100
scene.render.fps, scene.render.fps_base = 30,1
scene.view_settings.view_transform='Standard'
scene.render.use_sequencer=True
seq = scene.sequence_editor_create().strips
rows = [('NarutoV2','NARUTO   /   V2','Rasengan','Shadow Clone'),
        ('Sasuke','SASUKE','Chidori','Chidori Stream'),
        ('Sakura','SAKURA','Cherry Blossom Impact','Healing'),
        ('Kakashi','KAKASHI','Raikiri','Kamui'),
        ('Naruto','NARUTO   /   OPEN WORLD','Rasengan','Shadow Clone')]
frames = 96
scene.frame_start, scene.frame_end = 1,frames*len(rows)
base = seq.new_effect('Background','COLOR',1,1,length=scene.frame_end)
base.color=(.039,.069,.115)


def label(text,track,start,x,size,color):
    title=seq.new_effect(text,'TEXT',track,start,length=frames)
    title.text=text
    title.font_size=size
    title.location=(x,60/1080)
    title.color=(*color,1)


for i,(hero,display,e,q) in enumerate(rows):
    start=1+frames*i
    for side,key in enumerate('EQ'):
        paths=[images/f'{hero}_{key}_{f:02d}.jpg' for f in range(frames)]
        for path in paths:
            if not path.exists():
                raise FileNotFoundError(path)
        strip=seq.new_image(hero+key,str(paths[0]),2+side,start)
        for path in paths[1:]:
            strip.elements.append(path.name)
        strip.frame_final_duration=frames
        strip.transform.offset_x=-480+side*960
        strip.transform.offset_y=60
    label('E    /    '+e,4,start,.215,39,(.91,.96,1))
    label('Q    /    '+q,5,start,.785,39,(.91,.96,1))
    label(display,6,start,.5,30,(1,.70,.29))

scene.render.image_settings.media_type='VIDEO'
scene.render.image_settings.file_format='FFMPEG'
scene.render.ffmpeg.format='MPEG4'
scene.render.ffmpeg.codec='H264'
scene.render.ffmpeg.audio_codec='NONE'
scene.render.ffmpeg.constant_rate_factor='HIGH'
scene.render.filepath=str(output/'Team7_HandSeals.mp4')
bpy.ops.render.render(animation=True)
