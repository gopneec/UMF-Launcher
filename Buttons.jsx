(function(){
var root=File($.fileName).parent.fsName;
var doc=app.documents.add(DocumentColorSpace.RGB,192,48);
var sets=[["151515","444647","696B6D","939698","363839"],["0D230F","176127","278738","69C75B","14431E"],["101910","366638","478F47","B4F797","254226"]];
function rect(x,y,w,h,hex){
 var s=doc.pathItems.rectangle(48-y,x,w,h);s.stroked=false;s.filled=true;
 var c=new RGBColor(); c.red=parseInt(hex.slice(0,2),16);c.green=parseInt(hex.slice(2,4),16);c.blue=parseInt(hex.slice(4),16);s.fillColor=c;
}
try{
for(var i=0;i<3;i++){
 var l=doc.layers.add(); l.name=["Stone","Grass","Hover"][i];doc.activeLayer=l;
 var p=sets[i];rect(0,0,192,48,p[0]);rect(2,2,188,44,p[4]);rect(2,2,188,40,p[1]);rect(2,2,186,37,p[3]);rect(5,5,183,34,p[2]);
 rect(5,39,180,2,p[1]);rect(2,39,3,3,p[1]);rect(185,5,3,34,p[1]);
 for(var j=0;j<12;j++){rect(9+j*14,6+((j*7)%27),j%2?4:6,3,p[j%2?3:1]);doc.pathItems[0].opacity=12;}
 var opts=new ExportOptionsPNG24();opts.artBoardClipping=true;opts.antiAliasing=false;opts.transparency=false;
 doc.exportFile(new File(root+"/button"+i+".png"),ExportType.PNG24,opts);
 l.visible=false;
}
for(var k=0;k<doc.layers.length;k++)doc.layers[k].visible=true;
var save=new IllustratorSaveOptions();save.pdfCompatible=true;doc.saveAs(new File(root+"/Buttons.ai"),save);
}finally{doc.close(SaveOptions.DONOTSAVECHANGES);}
return "OK";
})();
