import ctypes as c, espeakng_loader as e,subprocess
lib=c.CDLL(e.get_library_path())
sr=lib.espeak_Initialize(2,0,e.get_data_path().rsplit("/",1)[0].encode(),0)
lib.espeak_SetVoiceByName(b'en-us')
@c.CFUNCTYPE(c.c_int,c.c_void_p,c.c_int,c.c_void_p)
def cb(p,n,ev):
 if p:audio.extend(c.string_at(p,n*2))
 return 0
lib.espeak_SetSynthCallback(cb)
for i,(voice,line) in enumerate([('en-us+m3','Good morning. What time does the train leave tomorrow?'),('es+f4','Buenos días, el tren sale a las nueve de la mañana.'),('en-us+m3','Thank you. Can I buy two tickets for the train?'),('es+f4','Por supuesto, puede comprar los billetes aquí.'),('fr+m3','Bonjour, je voudrais deux billets pour le train.')]):
 audio=bytearray()
 assert lib.espeak_SetVoiceByName(voice.encode())==0
 lib.espeak_SetParameter(1,155,0)
 assert lib.espeak_Synth(line.encode(),len(line.encode())+1,0,1,0,1,None,None)==0
 subprocess.run(['ffmpeg','-loglevel','error','-f','s16le','-ar',str(sr),'-i','-','-ar','16000','-f','s16le','-y','/tmp/t%d.raw'%i],input=audio)
