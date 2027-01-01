<?xml version="1.0" encoding="utf-8"?>
<ISO15745ProfileContainer xmlns="http://www.canopenfd.org/xml/1.0"
                         xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
  <!-- Synthetic parser fixture. The vendor ID is an arbitrary test value. -->
  <ISO15745Profile>
    <ProfileHeader>
      <ProfileIdentification>Probe device</ProfileIdentification>
      <ProfileRevision>1</ProfileRevision>
      <ProfileName>Joystick2D</ProfileName>
      <ProfileSource>EdsDcfNet</ProfileSource>
      <ProfileClassID>Device</ProfileClassID>
      <ISO15745Reference>
        <ISO15745Part>1</ISO15745Part>
        <ISO15745Edition>1</ISO15745Edition>
        <ProfileTechnology>CANopen FD</ProfileTechnology>
      </ISO15745Reference>
    </ProfileHeader>
    <ProfileBody xsi:type="ProfileBody_Device_CANopenFD" fileName="Joystick2D.xdc"
                 fileCreator="EdsDcfNet" fileCreationDate="2026-12-31" fileVersion="1">
      <DeviceIdentity>
        <vendorID>0x1234ABCD</vendorID>
        <deviceName>Joystick2D</deviceName>
      </DeviceIdentity>
      <DeviceFunction>
        <capabilities>
          <label lang="en">Joystick2D and status</label>
          <description lang="en">One TPDO carries ten bytes of process data.</description>
        </capabilities>
      </DeviceFunction>
    </ProfileBody>
  </ISO15745Profile>
  <ISO15745Profile>
    <ProfileHeader>
      <ProfileIdentification>Probe network</ProfileIdentification>
      <ProfileRevision>1</ProfileRevision>
      <ProfileName>Joystick2D</ProfileName>
      <ProfileSource>EdsDcfNet</ProfileSource>
      <ProfileClassID>CommunicationNetwork</ProfileClassID>
      <ISO15745Reference>
        <ISO15745Part>1</ISO15745Part>
        <ISO15745Edition>1</ISO15745Edition>
        <ProfileTechnology>CANopen FD</ProfileTechnology>
      </ISO15745Reference>
    </ProfileHeader>
    <ProfileBody xsi:type="ProfileBody_CommunicationNetwork_CANopenFD" fileName="Joystick2D.xdc"
                 fileCreator="EdsDcfNet" fileCreationDate="2026-12-31" fileVersion="1">
      <ApplicationLayers>
        <CANopenFDObjectList>
          <CANopenFDDataObject index="1000" name="Device type" objectType="8" dataType="07">
            <CANopenFDDataElement subIndex="00" name="Logical devices" dataType="05"
                modification="true" accessUSDO="ro" accessPDO="no" defaultValue="1"/>
            <CANopenFDDataElement subIndex="01" name="Joystick2D" dataType="07"
                modification="true" accessUSDO="ro" accessPDO="no" defaultValue="0x04870191"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1001" name="Error register" objectType="7" dataType="05">
            <CANopenFDDataElement subIndex="00" name="Errors" dataType="05"
                modification="true" accessUSDO="ro" accessPDO="t"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1017" name="Producer heartbeat" objectType="7" dataType="06">
            <CANopenFDDataElement subIndex="00" name="Interval" dataType="06" unit="ms"
                modification="true" accessUSDO="rw" accessPDO="no" defaultValue="0" actualValue="250"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1018" name="Identity" objectType="9" dataType="23">
            <CANopenFDDataElement subIndex="00" name="Highest sub-index" dataType="05"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="1"/>
            <CANopenFDDataElement subIndex="01" name="Vendor" dataType="07"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="0x1234ABCD"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1030" name="Versions" objectType="8" dataType="07">
            <CANopenFDDataElement subIndex="00" name="Highest sub-index" dataType="05"
                modification="true" accessUSDO="ro" accessPDO="no" defaultValue="2"/>
            <CANopenFDDataElement subIndex="01" name="Application layer" dataType="07"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="0x51500110"/>
            <CANopenFDDataElement subIndex="02" name="I/O profile" dataType="07"
                modification="true" accessUSDO="ro" accessPDO="no" defaultValue="0x19140100"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1032" name="Active errors" objectType="8" dataType="07">
            <CANopenFDDataElement subIndex="00" name="Count" dataType="05"
                modification="true" accessUSDO="ro" accessPDO="no"/>
            <CANopenFDDataElement subIndex="01" name="Latest error" dataType="07"
                modification="true" accessUSDO="ro" accessPDO="no"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1400" name="RPDO1 communication" objectType="9" dataType="20">
            <CANopenFDDataElement subIndex="00" name="Count" dataType="05"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="2"/>
            <CANopenFDDataElement subIndex="01" name="COB-ID" dataType="07"
                modification="true" accessUSDO="rw" accessPDO="no" actualValue="0x207"/>
            <CANopenFDDataElement subIndex="02" name="Transmission" dataType="05"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="255"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1600" name="RPDO1 mapping" objectType="9" dataType="21">
            <CANopenFDDataElement subIndex="00" name="Count" dataType="05"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="1"/>
            <CANopenFDDataElement subIndex="01" name="Entry 1" dataType="07"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="0x62000108"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1800" name="TPDO1 communication" objectType="9" dataType="20">
            <CANopenFDDataElement subIndex="00" name="Count" dataType="05"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="2"/>
            <CANopenFDDataElement subIndex="01" name="COB-ID" dataType="07"
                modification="true" accessUSDO="rw" accessPDO="no" actualValue="0x187"/>
            <CANopenFDDataElement subIndex="02" name="Transmission" dataType="05"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="255"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1A00" name="TPDO1 mapping" objectType="9" dataType="21">
            <CANopenFDDataElement subIndex="00" name="Count" dataType="05"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="6"/>
            <CANopenFDDataElement subIndex="01" name="Entry 1" dataType="07"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="0x64010110"/>
            <CANopenFDDataElement subIndex="02" name="Entry 2" dataType="07"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="0x64010210"/>
            <CANopenFDDataElement subIndex="03" name="Entry 3" dataType="07"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="0x60000408"/>
            <CANopenFDDataElement subIndex="04" name="Entry 4" dataType="07"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="0x60000308"/>
            <CANopenFDDataElement subIndex="05" name="Entry 5" dataType="07"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="0x60000208"/>
            <CANopenFDDataElement subIndex="06" name="Entry 6" dataType="07"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="0x60000108"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6000" name="Buttons" objectType="8" dataType="05">
            <CANopenFDDataElement subIndex="00" name="Count" dataType="05"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="4"/>
            <CANopenFDDataElement subIndex="01" name="Group 1" dataType="05"
                modification="true" accessUSDO="ro" accessPDO="t" defaultValue="0"/>
            <CANopenFDDataElement subIndex="02" name="Group 2" dataType="05"
                modification="true" accessUSDO="ro" accessPDO="t" defaultValue="0"/>
            <CANopenFDDataElement subIndex="03" name="Group 3" dataType="05"
                modification="true" accessUSDO="ro" accessPDO="t" defaultValue="0"/>
            <CANopenFDDataElement subIndex="04" name="Group 4" dataType="05"
                modification="true" accessUSDO="ro" accessPDO="t" defaultValue="0"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6200" name="Indicators" objectType="8" dataType="05">
            <CANopenFDDataElement subIndex="00" name="Count" dataType="05"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="1"/>
            <CANopenFDDataElement subIndex="01" name="LEDs" dataType="05"
                modification="true" accessUSDO="rw" accessPDO="r" defaultValue="0"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6401" name="Axes" objectType="8" dataType="03">
            <CANopenFDDataElement subIndex="00" name="Count" dataType="05"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="2"/>
            <CANopenFDDataElement subIndex="01" name="Axis 1" dataType="03"
                modification="true" accessUSDO="ro" accessPDO="t" defaultValue="0"/>
            <CANopenFDDataElement subIndex="02" name="Axis 2" dataType="03"
                modification="true" accessUSDO="ro" accessPDO="t" defaultValue="0"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="64A3" name="Interrupt enable" objectType="7" dataType="05">
            <CANopenFDDataElement subIndex="00" name="Enable" dataType="05"
                modification="true" accessUSDO="rw" accessPDO="no" defaultValue="0"/>
          </CANopenFDDataObject>
        </CANopenFDObjectList>
      </ApplicationLayers>
      <TransportLayers>
        <PhysicalLayer>
          <Bitrates>
            <supportedBitrates bitratesIndex="21" baseClock="40"/>
            <supportedBitrates bitratesIndex="22" baseClock="40"/>
            <supportedBitrates bitratesIndex="30" baseClock="40"/>
            <supportedBitrates bitratesIndex="31" baseClock="40"/>
          </Bitrates>
        </PhysicalLayer>
      </TransportLayers>
      <NetworkManagement>
        <CANopenFDGeneralProperties granularity="0" nrOfRxPDO="1" nrOfTxPDO="1"/>
        <deviceCommissioning nodeID="7" nodeName="Joystick2D" actualBitrates="21"
                             networkID="1" networkName="Lab" master="false"/>
      </NetworkManagement>
    </ProfileBody>
  </ISO15745Profile>
</ISO15745ProfileContainer>
