<?xml version="1.0" encoding="utf-8"?>
<ISO15745ProfileContainer xmlns="http://www.canopenfd.org/xml/1.0"
                         xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
  <!-- Synthetic parser fixture. The vendor ID is an arbitrary test value. -->
  <ISO15745Profile>
    <ProfileHeader>
      <ProfileIdentification>Probe device</ProfileIdentification>
      <ProfileRevision>1</ProfileRevision>
      <ProfileName>Inverter</ProfileName>
      <ProfileSource>EdsDcfNet</ProfileSource>
      <ProfileClassID>Device</ProfileClassID>
      <ISO15745Reference>
        <ISO15745Part>1</ISO15745Part>
        <ISO15745Edition>1</ISO15745Edition>
        <ProfileTechnology>CANopen FD</ProfileTechnology>
      </ISO15745Reference>
    </ProfileHeader>
    <ProfileBody xsi:type="ProfileBody_Device_CANopenFD" fileName="Inverter.xdc"
                 fileCreator="EdsDcfNet" fileCreationDate="2026-12-31" fileVersion="1">
      <DeviceIdentity>
        <vendorID>0x1234ABCD</vendorID>
        <deviceName>Inverter</deviceName>
      </DeviceIdentity>
      <DeviceFunction>
        <capabilities>
          <label lang="en">Inverter and status</label>
          <description lang="en">One TPDO carries ten bytes of process data.</description>
        </capabilities>
      </DeviceFunction>
    </ProfileBody>
  </ISO15745Profile>
  <ISO15745Profile>
    <ProfileHeader>
      <ProfileIdentification>Probe network</ProfileIdentification>
      <ProfileRevision>1</ProfileRevision>
      <ProfileName>Inverter</ProfileName>
      <ProfileSource>EdsDcfNet</ProfileSource>
      <ProfileClassID>CommunicationNetwork</ProfileClassID>
      <ISO15745Reference>
        <ISO15745Part>1</ISO15745Part>
        <ISO15745Edition>1</ISO15745Edition>
        <ProfileTechnology>CANopen FD</ProfileTechnology>
      </ISO15745Reference>
    </ProfileHeader>
    <ProfileBody xsi:type="ProfileBody_CommunicationNetwork_CANopenFD" fileName="Inverter.xdc"
                 fileCreator="EdsDcfNet" fileCreationDate="2026-12-31" fileVersion="1">
      <ApplicationLayers>
        <CANopenFDObjectList>
          <CANopenFDDataObject index="1000" name="Device type" objectType="8" dataType="07">
            <CANopenFDDataElement subIndex="00" name="Logical devices" dataType="05"
                modification="true" accessUSDO="ro" accessPDO="no" defaultValue="1"/>
            <CANopenFDDataElement subIndex="01" name="Inverter" dataType="07"
                modification="true" accessUSDO="ro" accessPDO="no" defaultValue="0x00610192"/>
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
          <CANopenFDDataObject index="1030" name="Parameter 1030" objectType="8" dataType="07">
            <CANopenFDDataElement subIndex="00" name="Value 0" dataType="05" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="2"/>
            <CANopenFDDataElement subIndex="01" name="Value 1" dataType="07" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="0x51500110"/>
            <CANopenFDDataElement subIndex="02" name="Value 2" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="0x19216100"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1032" name="Active errors" objectType="8" dataType="07">
            <CANopenFDDataElement subIndex="00" name="Count" dataType="05"
                modification="true" accessUSDO="ro" accessPDO="no"/>
            <CANopenFDDataElement subIndex="01" name="Latest error" dataType="07"
                modification="true" accessUSDO="ro" accessPDO="no"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1400" name="Parameter 1400" objectType="9" dataType="20">
            <CANopenFDDataElement subIndex="00" name="Value 0" dataType="05" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="2"/>
            <CANopenFDDataElement subIndex="01" name="Value 1" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="519"/>
            <CANopenFDDataElement subIndex="02" name="Value 2" dataType="05" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="255"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1600" name="Parameter 1600" objectType="9" dataType="21">
            <CANopenFDDataElement subIndex="00" name="Value 0" dataType="05" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="3"/>
            <CANopenFDDataElement subIndex="01" name="Value 1" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="0x61020020"/>
            <CANopenFDDataElement subIndex="02" name="Value 2" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="0x60400010"/>
            <CANopenFDDataElement subIndex="03" name="Value 3" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="0x60420010"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1800" name="Parameter 1800" objectType="9" dataType="20">
            <CANopenFDDataElement subIndex="00" name="Value 0" dataType="05" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="2"/>
            <CANopenFDDataElement subIndex="01" name="Value 1" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="391"/>
            <CANopenFDDataElement subIndex="02" name="Value 2" dataType="05" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="255"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1A00" name="Parameter 1A00" objectType="9" dataType="21">
            <CANopenFDDataElement subIndex="00" name="Value 0" dataType="05" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="4"/>
            <CANopenFDDataElement subIndex="01" name="Value 1" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="0x61030020"/>
            <CANopenFDDataElement subIndex="02" name="Value 2" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="0x60410010"/>
            <CANopenFDDataElement subIndex="03" name="Value 3" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="0x60440010"/>
            <CANopenFDDataElement subIndex="04" name="Value 4" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="0x60430010"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6040" name="Parameter 6040" objectType="7" dataType="06">
            <CANopenFDDataElement subIndex="00" name="Value 0" dataType="06" modification="true" accessUSDO="rw" accessPDO="r"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6041" name="Parameter 6041" objectType="7" dataType="06">
            <CANopenFDDataElement subIndex="00" name="Value 0" dataType="06" modification="true" accessUSDO="ro" accessPDO="t"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6042" name="Parameter 6042" objectType="7" dataType="03">
            <CANopenFDDataElement subIndex="00" name="Value 0" dataType="03" modification="true" accessUSDO="rw" accessPDO="r"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6043" name="Parameter 6043" objectType="7" dataType="03">
            <CANopenFDDataElement subIndex="00" name="Value 0" dataType="03" modification="true" accessUSDO="ro" accessPDO="t"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6044" name="Parameter 6044" objectType="7" dataType="03">
            <CANopenFDDataElement subIndex="00" name="Value 0" dataType="03" modification="true" accessUSDO="ro" accessPDO="t"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6060" name="Parameter 6060" objectType="7" dataType="02">
            <CANopenFDDataElement subIndex="00" name="Value 0" dataType="02" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="2"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6102" name="Parameter 6102" objectType="7" dataType="07">
            <CANopenFDDataElement subIndex="00" name="Value 0" dataType="07" modification="true" accessUSDO="rw" accessPDO="r"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6103" name="Parameter 6103" objectType="7" dataType="07">
            <CANopenFDDataElement subIndex="00" name="Value 0" dataType="07" modification="true" accessUSDO="ro" accessPDO="t"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6105" name="Predefined 16-bit value" objectType="7" dataType="06">
            <CANopenFDDataElement subIndex="00" name="Constant" dataType="06" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="0xFFFF"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6502" name="Parameter 6502" objectType="7" dataType="07">
            <CANopenFDDataElement subIndex="00" name="Value 0" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="2"/>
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
        <CANopenFDGeneralProperties granularity="0" nrOfTxPDO="1" nrOfRxPDO="1"/>
        <deviceCommissioning nodeID="7" nodeName="Inverter" actualBitrates="21"
                             networkID="1" networkName="Lab" master="false"/>
      </NetworkManagement>
    </ProfileBody>
  </ISO15745Profile>
</ISO15745ProfileContainer>
