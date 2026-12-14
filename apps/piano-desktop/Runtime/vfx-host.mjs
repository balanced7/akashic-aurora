// ClearScript accepts the embedded library as Unicode JSON strings. No byte/file
// ingestion or network loader is exposed in this host. modlib creates a decoder
// at module initialization even though its string path never calls it.
if(typeof globalThis.TextDecoder==='undefined')globalThis.TextDecoder=class{
 decode(){throw Error('Native VFX compiler accepts decoded strings only');}
};
