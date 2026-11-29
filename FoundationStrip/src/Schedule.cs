using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml;
namespace FoundationStrip
{
    internal static class Schedule
    {
        internal static readonly string[] Headers={"STT","Mã cấu kiện","Loại","Vị trí / trục","Dạng","Rộng đế (mm)","Dầm b × h (mm)","Chiều dài (m)","Ghi chú"};
        internal static string[][] Rows(Project p)=>p.Footings.Select((f,i)=>new[]{(i+1).ToString(),f.Code,f.Type,f.Location,f.Shape,f.BeamOnly?"":f.Width.ToString(CultureInfo.InvariantCulture),f.BeamSize,f.LengthM,f.Note}).ToArray();
        internal static void Export(Project p,string path)
        {
            var errors=p.Validate();if(errors.Count>0)throw new InvalidOperationException(string.Join("\n",errors));
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                using(var zip=ZipFile.Open(temp,ZipArchiveMode.Create)){
                    int count=p.Footings.Any(f=>f.BeamOnly)?2:1;
                    string overrides=string.Join("",Enumerable.Range(1,count).Select(i=>"<Override PartName=\"/xl/worksheets/sheet"+i+".xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>"));
                    Part(zip,"[Content_Types].xml","<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>"+overrides+"</Types>");
                    Part(zip,"_rels/.rels","<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
                    string sheets=string.Join("",Enumerable.Range(1,count).Select(i=>"<sheet name=\""+(i==1?"Móng băng":"Dầm riêng")+"\" sheetId=\""+i+"\" r:id=\"rId"+i+"\"/>"));
                    Part(zip,"xl/workbook.xml","<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets>"+sheets+"</sheets></workbook>");
                    Part(zip,"xl/_rels/workbook.xml.rels","<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"+string.Join("",Enumerable.Range(1,count).Select(i=>"<Relationship Id=\"rId"+i+"\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet"+i+".xml\"/>"))+"</Relationships>");
                    for(int i=1;i<=count;i++)WriteSheet(zip,i,new Project{Footings=p.Footings.Where(f=>f.BeamOnly==(i==2)).ToList()});
                }
                if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
        static void WriteSheet(ZipArchive zip,int index,Project p)
        {
            using(var stream=zip.CreateEntry("xl/worksheets/sheet"+index+".xml").Open())using(var w=XmlWriter.Create(stream,new XmlWriterSettings{Encoding=new UTF8Encoding(false)})){
                w.WriteStartElement("worksheet","http://schemas.openxmlformats.org/spreadsheetml/2006/main");w.WriteStartElement("sheetViews");w.WriteStartElement("sheetView");w.WriteAttributeString("workbookViewId","0");w.WriteStartElement("pane");w.WriteAttributeString("ySplit","1");w.WriteAttributeString("topLeftCell","A2");w.WriteAttributeString("state","frozen");w.WriteEndElement();w.WriteEndElement();w.WriteEndElement();
                w.WriteStartElement("cols");for(int i=0;i<9;i++){w.WriteStartElement("col");w.WriteAttributeString("min",(i+1).ToString());w.WriteAttributeString("max",(i+1).ToString());w.WriteAttributeString("width",i==3||i==8?"28":"19");w.WriteAttributeString("customWidth","1");w.WriteEndElement();}w.WriteEndElement();
                w.WriteStartElement("sheetData");var rows=new[]{Headers}.Concat(Rows(p)).Concat(new[]{new[]{"","TỔNG CHIỀU DÀI","","","","","",(p.Footings.Sum(f=>f.Length)/1000).ToString("R",CultureInfo.InvariantCulture),"Có bao gồm đoạn giao giữa các cấu kiện"}}).ToArray();
                for(int r=0;r<rows.Length;r++){w.WriteStartElement("row");w.WriteAttributeString("r",(r+1).ToString());for(int c=0;c<rows[r].Length;c++){
                    w.WriteStartElement("c");w.WriteAttributeString("r",((char)('A'+c)).ToString()+(r+1));
                    if(r>0&&(c==7||c==5&&r<=p.Footings.Count&&rows[r][c]!=""))w.WriteElementString("v",c==7?(r<=p.Footings.Count?(p.Footings[r-1].Length/1000).ToString("R",CultureInfo.InvariantCulture):rows[r][c]):rows[r][c]);
                    else{w.WriteAttributeString("t","inlineStr");w.WriteStartElement("is");w.WriteElementString("t",rows[r][c]??"");w.WriteEndElement();}w.WriteEndElement();}w.WriteEndElement();}
                w.WriteEndElement();w.WriteStartElement("autoFilter");w.WriteAttributeString("ref","A1:I"+(p.Footings.Count+1));w.WriteEndElement();w.WriteEndElement();
            }
        }
        static void Part(ZipArchive zip,string name,string body){using(var w=new StreamWriter(zip.CreateEntry(name).Open(),new UTF8Encoding(false)))w.Write(body);}
    }
}
