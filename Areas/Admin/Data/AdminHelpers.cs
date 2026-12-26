using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Web;

using RentalsNet.Helpers;
using RentalsNet.Models;


namespace RentalsNet.Areas.Admin.Data
{
    public class AdminHelpers
    {
       // private static readonly PLweb2Entities db = new PLweb2Entities();

        public static RentalHouses Hdata()
        {
            return (RentalHouses)HttpRuntime.Cache.Get("h_data") ?? Global.HouseData();
        }

        public static async Task GlobalCreate(int fileid, int entityid)
        {
            using (var db = new PLweb2Entities())
            {
                var Glist = db.RentalGlobalization.Where(x => x.FileId == fileid && x.EntityId == entityid).ToList();
                var activeLang = db.RentalLanguage.Where(x => x.Active).ToList();
                var filemap = db.RentalFileMapping.Find(fileid);
                if (filemap.HasTitle && !Glist.Any(x => x.FieldType == "Title"))
                {
                    foreach (var lng in activeLang)
                    {
                        var gline = new RentalGlobalization
                        {
                            HouseId = Hdata().HouseId,
                            EntityId = entityid,
                            FieldType = "Title",
                            FileId = fileid,
                            FileName = filemap.FileType,
                            Value = "",
                            LanguageId = lng.Id
                        };
                        db.RentalGlobalization.Add(gline);
                        await db.SaveChangesAsync().ConfigureAwait(false);
                    }
                }
                if (filemap.HasDescription && !Glist.Any(x => x.FieldType == "Description"))
                {
                    foreach (var lng in activeLang)
                    {
                        var gline = new RentalGlobalization
                        {
                            HouseId = Hdata().HouseId,
                            EntityId = entityid,
                            FieldType = "Description",
                            FileId = fileid,
                            FileName = filemap.FileType,
                            Value = "",
                            LanguageId = lng.Id
                        };
                        db.RentalGlobalization.Add(gline);
                        await db.SaveChangesAsync().ConfigureAwait(false);
                    }
                }
                if (filemap.HasText && !Glist.Any(x => x.FieldType == "Text"))
                {
                    foreach (var lng in activeLang)
                    {
                        var gline = new RentalGlobalization
                        {
                            HouseId = Hdata().HouseId,
                            EntityId = entityid,
                            FieldType = "Text",
                            FileId = fileid,
                            FileName = filemap.FileType,
                            Value = "",
                            LanguageId = lng.Id
                        };
                        db.RentalGlobalization.Add(gline);
                        await db.SaveChangesAsync().ConfigureAwait(false);
                    }
                }
            }
        }

        public static List<RentalGlobalization> GlobalList(int FileType, int DivId)
        {
            using (var db = new PLweb2Entities())
            {
                var globalEdit = db.RentalGlobalization.Where(x => x.FileId == FileType && x.EntityId == DivId
            && x.RentalLanguage.Active).OrderBy(o => o.LanguageId).ThenBy(o => o.Id).ToList();
                return globalEdit;
            }
        }

        public static async Task GlobalEdit(List<RentalGlobalization> globalEdit, int fileId)
        {
            if (globalEdit != null)
            {
                using (var db = new PLweb2Entities())
                {

                    foreach (var gl in globalEdit)
                    {
                        var exis = db.RentalGlobalization.Find(gl.Id);
                        exis.EntityId = gl.EntityId;
                        exis.FieldType = gl.FieldType;
                        exis.FileId = fileId;
                        exis.FileName = db.RentalFileMapping.Find(fileId).FileType;
                        exis.LanguageId = gl.LanguageId;
                        exis.Value = !string.IsNullOrWhiteSpace(gl.Value) ? gl.Value.Trim() : "";
                        db.Entry(exis).State = EntityState.Modified;
                    }
                    await db.SaveChangesAsync().ConfigureAwait(false);
                }
            }
        }

        public static byte[] ImageUploadToDB(HttpPostedFileBase files)
        {
            byte[] fileData = null; byte[] outputBytes = null;
            if (files != null && files.ContentLength > 0)
            {
                using (var binaryReader = new BinaryReader(files.InputStream))
                {
                    fileData = binaryReader.ReadBytes(files.ContentLength);
                }
                var jpegQuality = 30;
                Image image;
                using (var inputStream = new MemoryStream(fileData))
                {
                    image = Image.FromStream(inputStream);
                    var jpegEncoder = ImageCodecInfo.GetImageDecoders()
                      .First(c => c.FormatID == ImageFormat.Jpeg.Guid);
                    var encoderParameters = new EncoderParameters(1);
                    encoderParameters.Param[0] = new EncoderParameter(Encoder.Quality, jpegQuality);
                    using (var outputStream = new MemoryStream())
                    {
                        image.Save(outputStream, jpegEncoder, encoderParameters);
                        outputBytes = outputStream.ToArray();
                    }
                }
            }
            return outputBytes;
        }

        //public async Task CreatePayments()
        //{
        //    var temList = db.RentalBookTemp.Where(x => x.StartDate > DateTime.Now).ToList();
        //    foreach (var t in temList)
        //    {
        //        var temp = db.RentalTemporary.First(x => x.Bookid == t.Id);
        //        if (!db.RentalPaymentData.Any(x => x.TempId == temp.Id) && t.Paid < t.Amount)
        //        {
        //            var newpay = new RentalPaymentData
        //            {
        //                Amount = (decimal)(t.Amount - t.Paid),
        //                PaymentDate = t.StartDate.AddDays(-30),
        //                PaymentId = t.PaymentId,
        //                TempId = temp.Id,
        //                HouseId = t.HouseId,
        //                IsReccuring = false,
        //            };
        //            _ = db.RentalPaymentData.Add(newpay);
        //            _ = await db.SaveChangesAsync();
        //        }
        //    }
        //}

    }
}