'use strict';
const path=require('node:path');
const {version}=require('./package.json');
const release=path.join(__dirname,'release');
const distribution=path.join(release,'LumeDrive-Mac');
module.exports=Object.freeze({version,release,distribution,bundle:path.join(distribution,'Lume Drive.app'),archive:path.join(release,`LumeDrive-${version}-Mac-Universal.zip`)});
