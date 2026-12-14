import {createHarmony} from './harmony.mjs';
const harmony=createHarmony();
globalThis.harmonyConfigure=json=>harmony.configure(JSON.parse(json));
globalThis.harmonyReset=()=>harmony.reset();
globalThis.harmonyDiagnostics=()=>JSON.stringify(harmony.debug());
globalThis.harmonyAdvance=(json,time)=>{for(const event of JSON.parse(json))harmony.message(event.data,event.time);return JSON.stringify(harmony.advance(time));};
