'use strict';
const {contextBridge,ipcRenderer,webUtils}=require('electron');
contextBridge.exposeInMainWorld('lume',{
 call:(op,p)=>ipcRenderer.invoke('command',op,p),
 onState:fn=>ipcRenderer.on('state',(_e,value)=>fn(value)),
 onProgress:fn=>ipcRenderer.on('progress',(_e,value)=>fn(value)),
 drop:(files,parent)=>ipcRenderer.invoke('command','drop',{paths:Array.from(files).map(f=>webUtils.getPathForFile(f)),parent})
});
