using ArtNetSharp;
using ArtNetSharp.Communication;
using org.dmxc.wkdt.Light.RDM;
using RDMSharp;
using RDMSharp.RDM.Device.Module;
using RDMSharp.PayloadObject;

namespace ControlerRDMExample;

public abstract class AbstractRDMDeviceGeneratedMock : AbstractGeneratedRDMDevice
{
    internal static NodeInstance Node = ArtNet.Instance.Instances.OfType<NodeInstance>().First();
    public AbstractRDMDeviceGeneratedMock(UID uid, IReadOnlyCollection<IModule> modules) : base(uid, SubDevice.Root, modules)
    {
        Node.RequestRDMMessageReceived += Node_RequestRDMMessageReceived;
    }

    //protected override async Task SendRDMMessage(RDMMessage rdmMessage)
    //{
    //    if (this.UID == rdmMessage.DestUID || this.UID == rdmMessage.SourceUID)
    //    {
    //        Console.WriteLine("S:" + rdmMessage);
    //        await Node.SendArtRDM(rdmMessage);
    //    }
    //}

    private void Node_RequestRDMMessageReceived(object? sender, ArtNetSharp.Misc.RequestRDMMessageReceivedEventArgs e)
    {
        if (e.Handled)
            return;
        if (e.Request.DestUID.IsBroadcast || this.UID == e.Request.DestUID || this.UID == e.Request.SourceUID)
        {
            RDMMessage? response = null;
            try
            {
                response = processRequestMessage(e.Request);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"{ex.Message}");
            }
            if (response != null)
                e.SetResponse(response);

            Console.WriteLine($"Request:{Environment.NewLine}{e.Request}");
            if (e.Handled)
                Console.WriteLine($"Response:{Environment.NewLine}{e.Response}");
        }
    }
}
public class TestRDMDevice : AbstractRDMDeviceGeneratedMock
{
    public override EManufacturer ManufacturerID => (EManufacturer)0x6574;
    public override ushort DeviceModelID => 20;
    public override ERDM_ProductCategoryCoarse ProductCategoryCoarse => ERDM_ProductCategoryCoarse.CONTROL;
    public override ERDM_ProductCategoryFine ProductCategoryFine => ERDM_ProductCategoryFine.DATA_CONVERSION;

    private static readonly GeneratedPersonality[] PERSONALITYS = [
        new GeneratedPersonality(1, "5CH RGB",
            new Slot(0, ERDM_SlotCategory.INTENSITY, "Dimmer" ),
            new Slot(1, ERDM_SlotCategory.STROBE, "Strobe" , 33),
            new Slot(2, ERDM_SlotCategory.COLOR_ADD_RED, "Red" ),
            new Slot(3, ERDM_SlotCategory.COLOR_ADD_GREEN, "Green" ),
            new Slot(4, ERDM_SlotCategory.COLOR_ADD_BLUE, "Blue" )),
        new GeneratedPersonality(2, "8CH RGBAWY",
            new Slot(0, ERDM_SlotCategory.INTENSITY, "Dimmer" ),
            new Slot(1, ERDM_SlotCategory.STROBE, "Strobe" , 33),
            new Slot(2, ERDM_SlotCategory.COLOR_ADD_RED, "Red" ),
            new Slot(3, ERDM_SlotCategory.COLOR_ADD_GREEN, "Green" ),
            new Slot(4, ERDM_SlotCategory.COLOR_ADD_BLUE, "Blue" ),
            new Slot(5, ERDM_SlotCategory.COLOR_CORRECTION, "Amber" ),
            new Slot(6, ERDM_SlotCategory.COLOR_CORRECTION, "White" ),
            new Slot(7, ERDM_SlotCategory.COLOR_CORRECTION, "Yellow" )),
        new GeneratedPersonality(3, "9CH RGB 16-Bit",
            new Slot(0, ERDM_SlotCategory.INTENSITY, "Dimmer" ),
            new Slot(1, ERDM_SlotCategory.INTENSITY,ERDM_SlotType.SEC_FINE, "Dimmer Fine"),
            new Slot(2, ERDM_SlotCategory.STROBE, "Strobe" , 33),
            new Slot(3, ERDM_SlotCategory.COLOR_ADD_RED, "Red" ),
            new Slot(4, ERDM_SlotCategory.COLOR_ADD_RED, ERDM_SlotType.SEC_FINE,"Red Fine"),
            new Slot(5, ERDM_SlotCategory.COLOR_ADD_GREEN, "Green" ),
            new Slot(6, ERDM_SlotCategory.COLOR_ADD_GREEN, ERDM_SlotType.SEC_FINE,"Green Fine"),
            new Slot(7, ERDM_SlotCategory.COLOR_ADD_BLUE, "Blue" ),
            new Slot(8, ERDM_SlotCategory.COLOR_ADD_BLUE,ERDM_SlotType.SEC_FINE, "Blue Fine" ))];

    private static Sensor[] getSensors()
    {
        return new Sensor[]
        {
            new MockSensorTemp(0, 1, 3000),
            new MockSensorTemp(1, 2, 8000),
            new MockSensorTemp(2, 3, 12000),
            new MockSensorVolt3_3(3, 331),
            new MockSensorVolt5(4, 498)
        };
    }
    public override bool SupportQueued => true;

    // RDMSharp builds the device from modules: each module handles its parameters (labels, DMX address, personalities, ...).
    private static IReadOnlyCollection<IModule> getModules()
    {
        return new IModule[]
        {
            new DeviceLabelModule("Dummy Device 1"),
            new ManufacturerLabelModule("Dummy Manufacturer 9FFF"),
            new DeviceModelDescriptionModule("Test Model Description"),
            new SoftwareVersionModule(0x1234, "Dummy Software"),
            new BootSoftwareVersionModule(0x0123, "Dummy Bootloader Software"),
            new DMX_StartAddressModule(1),
            new DMX_PersonalityModule(1, PERSONALITYS),
            new SlotsModule(),
            new SensorsModule(getSensors()),
            new StatusMessagesModule(),
            new RealTimeClockModule(),
        };
    }

    public TestRDMDevice(UID uid) : base(uid, getModules())
    {
        Task.Run(async () =>
        {
            Random random = new Random();
            RDMStatusMessage rDMStatusMessage = new RDMStatusMessage(0, ERDM_Status.ADVISORY, ERDM_StatusMessage.WATTS, 500);
            statusMessageModule.AddStatusMessage(rDMStatusMessage);
            while (true)
            {
                await Task.Delay(1000);
                statusMessageModule.RemoveStatusMessage(rDMStatusMessage);
                rDMStatusMessage = new RDMStatusMessage(0, ERDM_Status.ADVISORY, ERDM_StatusMessage.WATTS, (short)random.Next(500, 600));
                statusMessageModule.AddStatusMessage(rDMStatusMessage);
            }
        });
    }

    private class MockSensorTemp : Sensor
    {
        public MockSensorTemp(in byte sensorId, byte number, short initValue) : base(sensorId, initValue, ERDM_SensorType.TEMPERATURE, ERDM_SensorUnit.CENTIGRADE, ERDM_UnitPrefix.CENTI, $"Mock Temp. {number}", -2000, 10000, 2000, 5000, true, true)
        {
            Task.Run(async () =>
            {
                Random random = new Random();
                while (true)
                {
                    await Task.Delay(300);
                    UpdateValue((short)random.Next((short)this.NormalMinimum, (short)(this.NormalMaximum + 10)));
                }
            });
        }
    }
    private class MockSensorVolt3_3 : Sensor
    {
        public MockSensorVolt3_3(in byte sensorId, short initValue) : base(sensorId, initValue, ERDM_SensorType.VOLTAGE, ERDM_SensorUnit.VOLTS_DC, ERDM_UnitPrefix.CENTI, $"Mock 3.3V Rail", -200, 500, 330, 360, true, true)
        {
            Task.Run(async () =>
            {
                Random random = new Random();
                while (true)
                {
                    await Task.Delay(300);
                    UpdateValue((short)random.Next((short)this.NormalMinimum, (short)(this.NormalMaximum + 10)));
                }
            });
        }
    }
    private class MockSensorVolt5 : Sensor
    {
        public MockSensorVolt5(in byte sensorId, short initValue) : base(sensorId, initValue, ERDM_SensorType.VOLTAGE, ERDM_SensorUnit.VOLTS_DC, ERDM_UnitPrefix.CENTI, $"Mock 5V Rail ", -200, 1000, 470, 530, true, true)
        {
            Task.Run(async () =>
            {
                Random random = new Random();
                while (true)
                {
                    await Task.Delay(300);
                    UpdateValue((short)random.Next((short)this.NormalMinimum, (short)(this.NormalMaximum + 10)));
                }
            });
        }
    }

    protected override void onDispose()
    {
        throw new NotImplementedException();
    }
}
