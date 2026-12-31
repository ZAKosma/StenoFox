import ctypes as c, espeakng_loader as e, audioop, pathlib
lib=c.CDLL(e.get_library_path())
lib.espeak_Initialize.argtypes=[c.c_int,c.c_int,c.c_char_p,c.c_int]
lib.espeak_Initialize.restype=c.c_int
rate=lib.espeak_Initialize(2,0,e.get_data_path().encode(),0)
assert rate>0
CB=c.CFUNCTYPE(c.c_int,c.POINTER(c.c_short),c.c_int,c.c_void_p)
chunks=[]
@CB
def callback(ptr,n,events):
 if ptr and n: chunks.append(c.string_at(ptr,n*2))
 return 0
lib.espeak_SetSynthCallback(callback)
lib.espeak_Synth.argtypes=[c.c_void_p,c.c_size_t,c.c_uint,c.c_int,c.c_uint,c.c_uint,c.c_void_p,c.c_void_p]
for lang,phrase in {'en':'Good morning. The meeting starts tomorrow at nine.','it':'Buongiorno, vorrei un caffè per favore.','es':'Buenos días, necesito comprar una computadora.','fr':'Bonjour, je voudrais un café avec du lait.','de':'Guten Morgen, das ist ein kleiner Test.','pt':'Bom dia, gostaria de tomar um café.'}.items():
 chunks.clear()
 assert lib.espeak_SetVoiceByName(lang.encode())==0
 lib.espeak_SetParameter(1,140,0)
 b=phrase.encode()+b'\0'
 assert lib.espeak_Synth(b,len(b),0,1,0,1,None,None)==0
 lib.espeak_Synchronize()
 pcm=audioop.ratecv(b''.join(chunks),2,1,rate,16000,None)[0]+b'\0'*32000
 pathlib.Path(lang+'.raw').write_bytes(pcm)
 print(lang,phrase)
