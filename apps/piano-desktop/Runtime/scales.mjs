export const SCALES=[
 ['ionian','Ionian · major',[0,2,4,5,7,9,11],[4,5,11]],
 ['dorian','Dorian',[0,2,3,5,7,9,10],[3,9]],
 ['phrygian','Phrygian',[0,1,3,5,7,8,10],[1,3]],
 ['lydian','Lydian',[0,2,4,6,7,9,11],[4,6]],
 ['mixolydian','Mixolydian',[0,2,4,5,7,9,10],[4,10]],
 ['aeolian','Aeolian · natural minor',[0,2,3,5,7,8,10],[3,8,10]],
 ['locrian','Locrian',[0,1,3,5,6,8,10],[1,3,6]],
 ['major-pentatonic','Major pentatonic',[0,2,4,7,9],[4,9]],
 ['minor-pentatonic','Minor pentatonic',[0,3,5,7,10],[3,5,10]],
 ['blues','Minor blues',[0,3,5,6,7,10],[3,5,6,7]],
 ['harmonic-minor','Harmonic minor',[0,2,3,5,7,8,11],[3,8,11]],
 ['melodic-minor','Melodic minor',[0,2,3,5,7,9,11],[3,9,11]],
].map(([id,name,intervals,characteristic])=>({id,name,intervals,characteristic}));
