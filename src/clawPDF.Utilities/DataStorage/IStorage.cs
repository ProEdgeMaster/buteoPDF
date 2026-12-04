namespace ButeoPDF.Utilities.DataStorage.Storage
{
    public interface IStorage
    {
        void SetData(Data data);
        void ReadData(string path);
        void WriteData(string path);
    }
}
