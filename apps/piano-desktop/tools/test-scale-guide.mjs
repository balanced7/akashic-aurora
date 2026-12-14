import assert from 'node:assert/strict';
import * as effects from '../Runtime/key-effects.mjs';
// An established guide must survive a normal confidence dip while a phrase continues.
const follow=effects.createScaleResolver?.()??effects.resolveScale;
const frame=(time,status='Likely',id='dorian',tonic=1)=>({time,status:'Ready',mode:{status,id,tonic}});
const first=follow({},frame(1),1);
assert(first.mask&(1<<1),'black-key tonic is in the guide');
assert.equal(follow({},frame(1.2,'Possible'),1.2).mask,first.mask,'confidence dip must not blank the scale');
assert.equal(follow({},frame(1.3,'Possible'),1.3).uncertain,true);
assert.equal(follow({},frame(1.4,'Likely','ionian',6),1.4).mask,first.mask,'new scale must settle');
assert.equal(follow({},frame(2.1,'Likely','ionian',6),2.1).tonic,6);
assert.equal(follow({},frame(2.2,'Listening','',-1),2.2).mask,0,'new phrase/reset clears old guide');
assert.equal(follow({},frame(2.3,'Possible'),2.3).mask,0,'an uncertain first guess is not a guide');
follow({},frame(3),3);
assert.equal(follow({},frame(3),4).mask,0,'dead analysis cannot leave a stale guide');
follow({},frame(5),5);
assert.equal(follow({scaleHighlight:false},frame(5.1),5.1).mask,0);
assert.equal(follow({},frame(5.2,'Possible'),5.2).mask,0,'turning off clears held state');
for(const tonic of [1,3,6,8,10]){
 const manual=follow({scaleChoice:'ionian',scaleTonic:tonic},null,6);
 assert.equal(manual.tonic,tonic);assert(manual.mask&(1<<tonic));
}
console.log('Scale guide continuity, reset, stale input, and black-key tonic checks passed');
