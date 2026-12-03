// Run from the Unity project root after the portable model export.
const fs = require('node:fs');
const path = require('node:path');
const validator = require(path.resolve('Builds/FoundryQA/ValidationTools/node_modules/gltf-validator'));

async function verify() {
    const directory = path.resolve('Builds/CharacterModels');
    const files = fs.readdirSync(directory).filter(name => name.endsWith('.glb')).sort();
    if (files.length !== 16) throw new Error('Expected all sixteen model exports');
    const results = [];
    for (const name of files) {
        const bytes = fs.readFileSync(path.join(directory,name));
        const report = await validator.validateBytes(new Uint8Array(bytes),{uri:name,maxIssues:100});
        const {numErrors:errors,numWarnings:warnings,messages} = report.issues;
        const doc = JSON.parse(bytes.subarray(20,20+bytes.readUInt32LE(12)).toString('utf8'));
        if (doc.skins[0].joints.length !== 14 || doc.animations.length < 13 || !doc.images.every(image=>Number.isInteger(image.bufferView)))
            throw new Error(name+' is missing its rig, motion or texture');
        const parts=doc.meshes[0].primitives;
        const hero=path.basename(name,'.glb').toLowerCase();
        const clips=new Set(doc.animations.map(clip=>clip.name));
        for(const move of ['Idle','Walk','Run','StrafeLeft','StrafeRight','Backpedal'])
            if(!clips.has(move)) throw new Error(name+' is missing '+move);
        for(const weaponHero of ['hawk','owl']) for(const move of ['Carry','Aim','Shot','Reload']) {
            const clip=weaponHero[0].toUpperCase()+weaponHero.slice(1)+move;
            if(clips.has(clip)!==(hero===weaponHero)) throw new Error(name+' has incorrect ownership of '+clip);
        }
        const equipped=fs.existsSync(path.resolve('Assets/_Project/Art/Characters/ArenaFigures/Source~/Regalia',hero+'.bin'));
        if(['wolf','fox','owl','hawk'].includes(hero)&&!equipped) throw new Error(name+' is missing its fitted equipment source');
        if(parts.length!==(equipped?2:1)) throw new Error(name+' has the wrong number of model parts');
        for(const part of parts) {
            const mat=doc.materials[part.material];
            const orm=mat.pbrMetallicRoughness.metallicRoughnessTexture;
            if(!orm||orm.index!==mat.occlusionTexture?.index || mat.pbrMetallicRoughness.baseColorTexture.index===orm.index)
                throw new Error(name+' is missing the packed surface texture');
            if(!Number.isInteger(part.attributes.JOINTS_0)||!Number.isInteger(part.attributes.WEIGHTS_0))
                throw new Error(name+' has an unskinned model part');
            if(!Number.isInteger(part.attributes.TANGENT)||!Number.isInteger(mat.normalTexture?.index))
                throw new Error(name+' has no tangent-space surface detail');
        }
        results.push({name,errors,warnings,parts:parts.length,clips:doc.animations.length,messages:messages.filter(m=>m.severity<=1)});
    }
    fs.writeFileSync('Builds/FoundryQA/Painted/glb-validation.json',JSON.stringify(results,null,2));
    console.table(results.map(({messages,...summary})=>summary));
    if (results.some(item=>item.errors || item.warnings)) process.exitCode=1;
}
verify().catch(error=>{console.error(error);process.exitCode=1;});
