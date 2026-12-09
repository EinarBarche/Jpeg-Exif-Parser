using System.Text;
using System.Buffers.Binary;

class ExifParsing()
{
    static readonly Dictionary<int, string> ExifTagNames = new Dictionary<int, string>();
    static double CalculateFraction(byte[] bytes)
    {
        // make sure the value was read fully
        if(bytes.Length != 8)
        {
            Console.WriteLine("Expected length to be 8 bytes");
            return -1;
        }
        // read the numerator and denominator parts
        uint numerator = BinaryPrimitives.ReadUInt32BigEndian(new ArraySegment<byte>(bytes, 0, 4));
        uint denominator = BinaryPrimitives.ReadUInt32BigEndian(new ArraySegment<byte>(bytes, 4, 4));
        // return error for invalid value
        if(denominator == 0)
        {
            Console.WriteLine("Invalid denominator");
            return -1;
        }
        //get and return the value
        return (double)numerator / denominator;
    }

    static (uint, uint) GetExifTags(BinaryReader binaryReader, long StartPosition, bool SaveFile, StreamWriter Out)
    {
        // The first 2 bytes are the number of entries in the tiff header 
        ushort ExifEntryCount = BinaryPrimitives.ReadUInt16BigEndian(binaryReader.ReadBytes(2));
        long StartTiffHeader = StartPosition;
        // create variables for the exififd offset and geo offset
        // exififd offset points to details like the creation date of the image
        // geo offset points to geolocation data
        uint ExififdOffset = 0;
        uint GeoOffset = 0;

        for (int i = 0; i < ExifEntryCount; i++)
        {
            // each entry is 12 bytes
            // split each entry by tag,format,count,data
            byte[] Entry = binaryReader.ReadBytes(12);
            var TagId = new ArraySegment<byte>(Entry, 0, 2);
            var Format = new ArraySegment<byte>(Entry, 2, 2);
            var ComponentCount = new ArraySegment<byte>(Entry, 4, 4);
            var Data = new ArraySegment<byte>(Entry, 8, 4);

            // the tag is a 2 byte unsigned int that says what the item is
            ushort Tag = BinaryPrimitives.ReadUInt16BigEndian(TagId.ToArray());
            // the format maps integer to data type
            ushort FormatId = BinaryPrimitives.ReadUInt16BigEndian(Format.ToArray());
            // components is the length of the data e.g. number of chars in string
            int Components = BinaryPrimitives.ReadInt32BigEndian(ComponentCount.ToArray());

            if (Tag == 0x8769)
            {
                ExififdOffset = BinaryPrimitives.ReadUInt32BigEndian(Data.ToArray());
            }

            if (Tag == 0x8825)
            {
                GeoOffset = BinaryPrimitives.ReadUInt32BigEndian(Data.ToArray());
            }
            // string format
            if (FormatId == 2)
            {
                string entry_data;
                // save the position to reset it later
                long position = binaryReader.BaseStream.Position;
                // if the string length is more than 4, it stores an offset instead of storing it directly
                if (Components > 4)
                {
                    // read the offset
                    uint DataOffset = BinaryPrimitives.ReadUInt32BigEndian(Data);
                    // add the offset to the start of the tiff header
                    binaryReader.BaseStream.Position = StartTiffHeader + DataOffset;
                    // read the string
                    entry_data = Encoding.UTF8.GetString(binaryReader.ReadBytes(Components));
                }
                else
                {
                    // otherwise the string is stored directly
                    entry_data = Encoding.UTF8.GetString(Data);
                }
                // go back to the original position
                binaryReader.BaseStream.Position = position;
                // display the data to the user 

                // make sure the string is not empty in case the file is incomplete
                if (entry_data.Length == 0)
                {
                    Console.WriteLine("Invalid Exif Entry");
                    continue;
                }
                if (ExifTagNames.ContainsKey(Tag))
                {
                    // Print to console and optionally save to file
                    Console.WriteLine(ExifTagNames[Tag] + ": " + entry_data);
                    if (SaveFile)
                    {
                        Out.WriteLine(ExifTagNames[Tag] + ": " + entry_data);
                    }
                }
                else
                {
                    // Print to console and optionally save to file
                    Console.WriteLine("Tag name unknown: " + entry_data);
                    if (SaveFile)
                    {
                        Out.WriteLine("Tag name unknown: " + entry_data);
                    }
                }
            }

            // unsigned integer format used for GPS location
            else if (FormatId == 5)
            {
                long Position = binaryReader.BaseStream.Position;
                uint DataOffset = BinaryPrimitives.ReadUInt32BigEndian(Data);
                binaryReader.BaseStream.Position = StartTiffHeader + DataOffset;
                // split and format each component of the latitude/longtitude
                double Degrees = CalculateFraction(binaryReader.ReadBytes(8));
                double Minutes = CalculateFraction(binaryReader.ReadBytes(8));
                double Seconds = CalculateFraction(binaryReader.ReadBytes(8));
                // check for errors
                if (Degrees < 0 || Minutes < 0 || Seconds < 0)
                {
                    continue;
                }
                // display only the values in the names table
                if (ExifTagNames.ContainsKey(Tag)) {
                    Console.WriteLine(ExifTagNames[Tag] + ": " + $"{Math.Round(Degrees + (Minutes / 60.0) + (Seconds / 3600.0), 4)}");
                    // save to file
                    if (SaveFile)
                    {
                        Out.WriteLine(ExifTagNames[Tag] + ": " + $"{Math.Round(Degrees + (Minutes / 60.0) + (Seconds / 3600.0), 4)}");
                    }
                }
                // reset the position
                binaryReader.BaseStream.Position = Position;
            }
        }

        return (ExififdOffset, GeoOffset);
    }

    static void Main(string[] args)
    {
        // input the important exif tags into the dictionary
        ExifTagNames.Add(0x010f, "Camera Maker");
        ExifTagNames.Add(0x0110, "Camera Model");
        ExifTagNames.Add(0x013b, "Author");
        ExifTagNames.Add(0x8298, "Copyright");
        ExifTagNames.Add(0x9c9b, "Title");
        ExifTagNames.Add(0x10e, "Title");
        ExifTagNames.Add(0x9003, "Date taken");
        ExifTagNames.Add(0x9004, "Create Date");
        ExifTagNames.Add(0x9291, "SubSecTimeOriginal");
        ExifTagNames.Add(0x9292, "SubSecTime");
        ExifTagNames.Add(0x0001, "GPSLatitudeRef");
        ExifTagNames.Add(0x0003, "GPSLongtitudeRef");
        ExifTagNames.Add(0x0002, "GPSLatitude");
        ExifTagNames.Add(0x0004, "GPSLongitude");

        // Check if the user gave an argument
        if(args.Length == 0 || args[0].Length == 0)
        {
            Console.WriteLine("Usage: program.exe \"ImagePath\"");
            Console.Write("Press any key to exit");
            Console.ReadKey();
            return;
        }
        if (!File.Exists(args[0]))
        {
            Console.WriteLine("Could not find the file");
            return;
        }
        // Load the file from the given path
        FileStream ImageFile = File.Open($@"{args[0]}", FileMode.Open);
        // Create binary reader to manage reading the file
        BinaryReader BinaryReader = new BinaryReader(ImageFile);
        // Every JPEG file starts with FFD8
        bool isJpg = BitConverter.ToString(BinaryReader.ReadBytes(2)) == "FF-D8";
        if (!isJpg)
        {
            Console.WriteLine("This file is not a jpeg");
            Console.Write("Press any key to exit");
            Console.ReadKey();
            return;
        }

        // First read the marker and length (4 bytes), then check the header (6 bytes)
        while (BinaryReader.ReadBytes(4).Length > 0 && Encoding.ASCII.GetString(BinaryReader.ReadBytes(6)) != "Exif\0\0")
        {
            // Go back 8 bytes (header(6) and length(2)) to read the length
            BinaryReader.BaseStream.Position -= 8;
            ushort length = BinaryPrimitives.ReadUInt16BigEndian(BinaryReader.ReadBytes(2));

            // Go to the next segment by adding the length, -2 because length includes the segment length bytes
            // which are already read
            BinaryReader.BaseStream.Position += length - 2;
        }

        // Go back 6 bytes to read the header again
        BinaryReader.BaseStream.Position -= 6;

        bool ExifData = false;
        // Validate the exif header
        if (Encoding.ASCII.GetString(BinaryReader.ReadBytes(6)) == "Exif\0\0")
        {
            ExifData = true;
        }
        else
        {
            Console.WriteLine("No exif data in image");
            Console.Write("Press any key to exit");
            Console.ReadKey();
            return;
        }

        if (ExifData)
        {
            Console.Write("Do you want to save the data to a text file? (Yes/No) ");
            string SaveName = "";
            StreamWriter OutputFileStream = null;
            bool SaveFile = Console.ReadLine().ToLower() == "yes";
            if (SaveFile)
            {
                // repeat untill user enters a valid name
                while (SaveName.Length == 0 || File.Exists(SaveName + ".txt") )
                {
                    if(SaveName.Length > 0)
                    {
                        Console.WriteLine("A file with this name already exists");
                    }
                    Console.Write("Enter a name for the file: ");
                    SaveName = Console.ReadLine();
                }
                // Save the file as text
                OutputFileStream = new StreamWriter(SaveName.Replace(".txt", "") + ".txt");
            }

            // The tiff header starts after the Exif header
            long StartTiffHeader = BinaryReader.BaseStream.Position;
       
            // Check that the file uses big-endian byte order
            if ((Encoding.ASCII.GetString(BinaryReader.ReadBytes(2)) != "MM"))
            {
                Console.WriteLine("Expected big-endian byte order");
                Console.Write("Press any key to exit");
                Console.ReadKey();
                return;
            }
            // Skip to the exif tags
            BinaryReader.BaseStream.Position += 6;

            // get the exififd and geo offsets
            (uint, uint) Offsets = GetExifTags(BinaryReader, StartTiffHeader, SaveFile, OutputFileStream);

            // if a exififd offset was found
            if (Offsets.Item1 > 0)
            {
                BinaryReader.BaseStream.Position = StartTiffHeader + Offsets.Item1;
                GetExifTags(BinaryReader, StartTiffHeader, SaveFile, OutputFileStream);
            }
            // if a geo offset was found
            if (Offsets.Item2 > 0)
            {
                BinaryReader.BaseStream.Position = StartTiffHeader + Offsets.Item2;
                GetExifTags(BinaryReader, StartTiffHeader, SaveFile, OutputFileStream);
            }
            if (SaveFile)
            {
                // Call dispose to complete output file writing
                OutputFileStream.Dispose();
                Console.WriteLine($"Saved output file as {SaveName + ".txt"}");
            }
        }
        Console.Write("Press any key to exit");
        Console.ReadKey();
    }
}