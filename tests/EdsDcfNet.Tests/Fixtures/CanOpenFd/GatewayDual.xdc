<?xml version="1.0" encoding="utf-8"?>
<ISO15745ProfileContainer xmlns="http://www.canopenfd.org/xml/1.0"
                         xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance">
  <!-- Synthetic parser fixture. The vendor ID is an arbitrary test value. -->
  <ISO15745Profile>
    <ProfileHeader>
      <ProfileIdentification>Probe device</ProfileIdentification>
      <ProfileRevision>1</ProfileRevision>
      <ProfileName>GatewayDual</ProfileName>
      <ProfileSource>EdsDcfNet</ProfileSource>
      <ProfileClassID>Device</ProfileClassID>
      <ISO15745Reference>
        <ISO15745Part>1</ISO15745Part>
        <ISO15745Edition>1</ISO15745Edition>
        <ProfileTechnology>CANopen FD</ProfileTechnology>
      </ISO15745Reference>
    </ProfileHeader>
    <ProfileBody xsi:type="ProfileBody_Device_CANopenFD" fileName="GatewayDual.xdc"
                 fileCreator="EdsDcfNet" fileCreationDate="2026-12-31" fileVersion="1">
      <DeviceIdentity>
        <vendorID>0x1234ABCD</vendorID>
        <deviceName>GatewayDual</deviceName>
      </DeviceIdentity>
      <DeviceFunction>
        <capabilities>
          <label lang="en">IO-Link</label>
          <description lang="en">Synthetic IO-Link gateway with byte PDOs.</description>
        </capabilities>
      </DeviceFunction>
    </ProfileBody>
  </ISO15745Profile>
  <ISO15745Profile>
    <ProfileHeader>
      <ProfileIdentification>Probe network</ProfileIdentification>
      <ProfileRevision>1</ProfileRevision>
      <ProfileName>GatewayDual</ProfileName>
      <ProfileSource>EdsDcfNet</ProfileSource>
      <ProfileClassID>CommunicationNetwork</ProfileClassID>
      <ISO15745Reference>
        <ISO15745Part>1</ISO15745Part>
        <ISO15745Edition>1</ISO15745Edition>
        <ProfileTechnology>CANopen FD</ProfileTechnology>
      </ISO15745Reference>
    </ProfileHeader>
    <ProfileBody xsi:type="ProfileBody_CommunicationNetwork_CANopenFD" fileName="GatewayDual.xdc"
                 fileCreator="EdsDcfNet" fileCreationDate="2026-12-31" fileVersion="1">
      <ApplicationLayers>
        <CANopenFDObjectList>
          <CANopenFDDataObject index="0060" name="Port block type" objectType="5" dataType="07">
            <CANopenFDDataElement subIndex="00" name="Bits" dataType="07" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="0x00000180"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="0080" name="Identification type" objectType="6" dataType="07">
            <CANopenFDDataElement subIndex="00" name="Highest" dataType="05" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="11"/>
            <CANopenFDDataElement subIndex="01" name="State" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="5"/>
            <CANopenFDDataElement subIndex="02" name="Cycle" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="5"/>
            <CANopenFDDataElement subIndex="03" name="Revision" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="5"/>
            <CANopenFDDataElement subIndex="04" name="Vendor" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="6"/>
            <CANopenFDDataElement subIndex="05" name="Device" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="7"/>
            <CANopenFDDataElement subIndex="06" name="Serial" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="9"/>
            <CANopenFDDataElement subIndex="0A" name="Output size" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="5"/>
            <CANopenFDDataElement subIndex="0B" name="Input size" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="5"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="0081" name="History type" objectType="6" dataType="07">
            <CANopenFDDataElement subIndex="00" name="Highest" dataType="05" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="13"/>
            <CANopenFDDataElement subIndex="01" name="Capacity" dataType="07" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="5"/>
            <CANopenFDDataElement subIndex="02" name="Newest" dataType="07" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="5"/>
            <CANopenFDDataElement subIndex="03" name="Acknowledged" dataType="07" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="5"/>
            <CANopenFDDataElement subIndex="04" name="Available" dataType="07" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="5"/>
            <CANopenFDDataElement subIndex="05" name="Control" dataType="07" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="6"/>
            <CANopenFDDataElement subIndex="06" name="Log 1" dataType="07" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="27"/>
            <CANopenFDDataElement subIndex="07" name="Log 2" dataType="07" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="27"/>
            <CANopenFDDataElement subIndex="08" name="Log 3" dataType="07" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="27"/>
            <CANopenFDDataElement subIndex="09" name="Log 4" dataType="07" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="27"/>
            <CANopenFDDataElement subIndex="0A" name="Log 5" dataType="07" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="27"/>
            <CANopenFDDataElement subIndex="0B" name="Log 6" dataType="07" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="27"/>
            <CANopenFDDataElement subIndex="0C" name="Log 7" dataType="07" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="27"/>
            <CANopenFDDataElement subIndex="0D" name="Log 8" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="27"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="0082" name="Settings type" objectType="6" dataType="07">
            <CANopenFDDataElement subIndex="00" name="Highest" dataType="05" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="9"/>
            <CANopenFDDataElement subIndex="01" name="Mode" dataType="07" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="5"/>
            <CANopenFDDataElement subIndex="02" name="Cycle" dataType="07" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="5"/>
            <CANopenFDDataElement subIndex="03" name="Revision" dataType="07" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="5"/>
            <CANopenFDDataElement subIndex="04" name="Vendor" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="6"/>
            <CANopenFDDataElement subIndex="05" name="Device" dataType="07" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="7"/>
            <CANopenFDDataElement subIndex="06" name="Serial" dataType="07" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="9"/>
            <CANopenFDDataElement subIndex="07" name="Verify" dataType="07" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="5"/>
            <CANopenFDDataElement subIndex="08" name="Storage" dataType="07" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="5"/>
            <CANopenFDDataElement subIndex="09" name="Backup" dataType="07" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="10"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="0083" name="Acyclic service type" objectType="6" dataType="07">
            <CANopenFDDataElement subIndex="00" name="Highest" dataType="05" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="4"/>
            <CANopenFDDataElement subIndex="01" name="Request" dataType="07" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="10"/>
            <CANopenFDDataElement subIndex="02" name="Pending" dataType="07" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="5"/>
            <CANopenFDDataElement subIndex="03" name="Error" dataType="07" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="6"/>
            <CANopenFDDataElement subIndex="04" name="Reply" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="10"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1000" name="Device type" objectType="8" dataType="07">
            <CANopenFDDataElement subIndex="00" name="Logical devices" dataType="05"
                modification="true" accessUSDO="ro" accessPDO="no" defaultValue="1"/>
            <CANopenFDDataElement subIndex="01" name="GatewayDual" dataType="07"
                modification="true" accessUSDO="ro" accessPDO="no" defaultValue="0x000001CF"/>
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
                modification="true" accessUSDO="ro" accessPDO="no" defaultValue="3"/>
            <CANopenFDDataElement subIndex="01" name="Application layer" dataType="07"
                modification="false" accessUSDO="ro" accessPDO="no" defaultValue="0x51500110"/>
            <CANopenFDDataElement subIndex="02" name="Gateway mapping" dataType="07"
                modification="true" accessUSDO="ro" accessPDO="no" defaultValue="0x1CF40100"/>
            <CANopenFDDataElement subIndex="03" name="Gateway base" dataType="07" modification="true" accessUSDO="ro" accessPDO="no" defaultValue="0x1CF20100"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1032" name="Active errors" objectType="8" dataType="07">
            <CANopenFDDataElement subIndex="00" name="Count" dataType="05"
                modification="true" accessUSDO="ro" accessPDO="no"/>
            <CANopenFDDataElement subIndex="01" name="Latest error" dataType="07"
                modification="true" accessUSDO="ro" accessPDO="no"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1400" name="RPDO1 communication" objectType="9" dataType="20">
            <CANopenFDDataElement subIndex="00" name="Highest" dataType="05" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="2"/>
            <CANopenFDDataElement subIndex="01" name="COB-ID" dataType="07" modification="true" accessUSDO="rw" accessPDO="no" actualValue="0x207"/>
            <CANopenFDDataElement subIndex="02" name="Transmission" dataType="05" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="255"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1600" name="RPDO1 mapping" objectType="9" dataType="21">
            <CANopenFDDataElement subIndex="00" name="Highest" dataType="05" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="1"/>
            <CANopenFDDataElement subIndex="01" name="First byte" dataType="07" modification="true" accessUSDO="rw" accessPDO="no" defaultValue="0x60010208" actualValue="0x60110208"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1800" name="TPDO1 communication" objectType="9" dataType="20">
            <CANopenFDDataElement subIndex="00" name="Highest" dataType="05" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="2"/>
            <CANopenFDDataElement subIndex="01" name="COB-ID" dataType="07" modification="true" accessUSDO="rw" accessPDO="no" actualValue="0x187"/>
            <CANopenFDDataElement subIndex="02" name="Transmission" dataType="05" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="255"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="1A00" name="TPDO1 mapping" objectType="9" dataType="21">
            <CANopenFDDataElement subIndex="00" name="Highest" dataType="05" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="1"/>
            <CANopenFDDataElement subIndex="01" name="First byte" dataType="07" modification="true" accessUSDO="rw" accessPDO="no" defaultValue="0x60000208" actualValue="0x60100208"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6000" name="Input bytes" objectType="8" dataType="05">
            <CANopenFDDataElement subIndex="00" name="Highest" dataType="05" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="33"/>
            <CANopenFDDataElement subIndex="01" name="Flags" dataType="05" modification="true" accessUSDO="ro" accessPDO="t" accessSRDO="tx" defaultValue="0"/>
            <CANopenFDDataElement subIndex="02" name="Byte 1" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="03" name="Byte 2" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="04" name="Byte 3" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="05" name="Byte 4" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="06" name="Byte 5" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="07" name="Byte 6" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="08" name="Byte 7" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="09" name="Byte 8" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="0A" name="Byte 9" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="0B" name="Byte 10" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="0C" name="Byte 11" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="0D" name="Byte 12" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="0E" name="Byte 13" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="0F" name="Byte 14" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="10" name="Byte 15" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="11" name="Byte 16" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="12" name="Byte 17" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="13" name="Byte 18" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="14" name="Byte 19" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="15" name="Byte 20" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="16" name="Byte 21" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="17" name="Byte 22" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="18" name="Byte 23" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="19" name="Byte 24" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="1A" name="Byte 25" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="1B" name="Byte 26" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="1C" name="Byte 27" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="1D" name="Byte 28" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="1E" name="Byte 29" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="1F" name="Byte 30" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="20" name="Byte 31" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="21" name="Byte 32" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6001" name="Output bytes" objectType="8" dataType="05">
            <CANopenFDDataElement subIndex="00" name="Highest" dataType="05" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="33"/>
            <CANopenFDDataElement subIndex="01" name="Flags" dataType="05" modification="true" accessUSDO="wo" accessPDO="r" accessSRDO="rx" defaultValue="0"/>
            <CANopenFDDataElement subIndex="02" name="Byte 1" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="03" name="Byte 2" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="04" name="Byte 3" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="05" name="Byte 4" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="06" name="Byte 5" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="07" name="Byte 6" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="08" name="Byte 7" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="09" name="Byte 8" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="0A" name="Byte 9" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="0B" name="Byte 10" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="0C" name="Byte 11" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="0D" name="Byte 12" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="0E" name="Byte 13" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="0F" name="Byte 14" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="10" name="Byte 15" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="11" name="Byte 16" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="12" name="Byte 17" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="13" name="Byte 18" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="14" name="Byte 19" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="15" name="Byte 20" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="16" name="Byte 21" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="17" name="Byte 22" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="18" name="Byte 23" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="19" name="Byte 24" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="1A" name="Byte 25" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="1B" name="Byte 26" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="1C" name="Byte 27" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="1D" name="Byte 28" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="1E" name="Byte 29" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="1F" name="Byte 30" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="20" name="Byte 31" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="21" name="Byte 32" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6002" name="Port information" objectType="9" dataType="80">
            <CANopenFDDataElement subIndex="00" name="Highest" dataType="05" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="11"/>
            <CANopenFDDataElement subIndex="01" name="State" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="02" name="Cycle" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="03" name="Revision" dataType="05" modification="true" accessUSDO="ro" accessPDO="no"/>
            <CANopenFDDataElement subIndex="04" name="Vendor" dataType="06" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="05" name="Device" dataType="07" modification="true" accessUSDO="rw" accessPDO="t"/>
            <CANopenFDDataElement subIndex="06" name="Serial" dataType="09" modification="true" accessUSDO="ro" accessPDO="no"/>
            <CANopenFDDataElement subIndex="0A" name="Output size" dataType="05" modification="true" accessUSDO="rw" accessPDO="r" defaultValue="1"/>
            <CANopenFDDataElement subIndex="0B" name="Input size" dataType="05" modification="true" accessUSDO="ro" accessPDO="t" defaultValue="32"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6003" name="History" objectType="9" dataType="81">
            <CANopenFDDataElement subIndex="00" name="Highest" dataType="05" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="13"/>
            <CANopenFDDataElement subIndex="01" name="Capacity" dataType="05" modification="true" accessUSDO="ro" accessPDO="t" defaultValue="8"/>
            <CANopenFDDataElement subIndex="02" name="Newest" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="03" name="Acknowledged" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="04" name="Available" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="05" name="Control" dataType="06" modification="true" accessUSDO="rw" accessPDO="no"/>
            <CANopenFDDataElement subIndex="06" name="Log 1" dataType="1B" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="07" name="Log 2" dataType="1B" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="08" name="Log 3" dataType="1B" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="09" name="Log 4" dataType="1B" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="0A" name="Log 5" dataType="1B" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="0B" name="Log 6" dataType="1B" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="0C" name="Log 7" dataType="1B" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="0D" name="Log 8" dataType="1B" modification="true" accessUSDO="ro" accessPDO="t"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6004" name="Input block" objectType="7" dataType="60">
            <CANopenFDDataElement subIndex="00" name="Input" dataType="60" modification="true" accessUSDO="ro" accessPDO="t" accessSRDO="tx"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6005" name="Output block" objectType="7" dataType="60">
            <CANopenFDDataElement subIndex="00" name="Output" dataType="60" modification="true" accessUSDO="wo" accessPDO="r" accessSRDO="rx"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6010" name="Input bytes" objectType="8" dataType="05">
            <CANopenFDDataElement subIndex="00" name="Highest" dataType="05" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="33"/>
            <CANopenFDDataElement subIndex="01" name="Flags" dataType="05" modification="true" accessUSDO="ro" accessPDO="t" accessSRDO="tx" defaultValue="0"/>
            <CANopenFDDataElement subIndex="02" name="Byte 1" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="03" name="Byte 2" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="04" name="Byte 3" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="05" name="Byte 4" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="06" name="Byte 5" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="07" name="Byte 6" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="08" name="Byte 7" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="09" name="Byte 8" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="0A" name="Byte 9" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="0B" name="Byte 10" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="0C" name="Byte 11" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="0D" name="Byte 12" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="0E" name="Byte 13" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="0F" name="Byte 14" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="10" name="Byte 15" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="11" name="Byte 16" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="12" name="Byte 17" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="13" name="Byte 18" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="14" name="Byte 19" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="15" name="Byte 20" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="16" name="Byte 21" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="17" name="Byte 22" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="18" name="Byte 23" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="19" name="Byte 24" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="1A" name="Byte 25" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="1B" name="Byte 26" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="1C" name="Byte 27" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="1D" name="Byte 28" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="1E" name="Byte 29" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="1F" name="Byte 30" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="20" name="Byte 31" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="21" name="Byte 32" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6011" name="Output bytes" objectType="8" dataType="05">
            <CANopenFDDataElement subIndex="00" name="Highest" dataType="05" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="33"/>
            <CANopenFDDataElement subIndex="01" name="Flags" dataType="05" modification="true" accessUSDO="wo" accessPDO="r" accessSRDO="rx" defaultValue="0"/>
            <CANopenFDDataElement subIndex="02" name="Byte 1" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="03" name="Byte 2" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="04" name="Byte 3" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="05" name="Byte 4" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="06" name="Byte 5" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="07" name="Byte 6" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="08" name="Byte 7" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="09" name="Byte 8" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="0A" name="Byte 9" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="0B" name="Byte 10" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="0C" name="Byte 11" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="0D" name="Byte 12" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="0E" name="Byte 13" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="0F" name="Byte 14" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="10" name="Byte 15" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="11" name="Byte 16" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="12" name="Byte 17" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="13" name="Byte 18" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="14" name="Byte 19" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="15" name="Byte 20" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="16" name="Byte 21" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="17" name="Byte 22" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="18" name="Byte 23" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="19" name="Byte 24" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="1A" name="Byte 25" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="1B" name="Byte 26" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="1C" name="Byte 27" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="1D" name="Byte 28" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="1E" name="Byte 29" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="1F" name="Byte 30" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="20" name="Byte 31" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
            <CANopenFDDataElement subIndex="21" name="Byte 32" dataType="05" modification="true" accessUSDO="wo" accessPDO="r"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6012" name="Port information" objectType="9" dataType="80">
            <CANopenFDDataElement subIndex="00" name="Highest" dataType="05" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="11"/>
            <CANopenFDDataElement subIndex="01" name="State" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="02" name="Cycle" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="03" name="Revision" dataType="05" modification="true" accessUSDO="ro" accessPDO="no"/>
            <CANopenFDDataElement subIndex="04" name="Vendor" dataType="06" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="05" name="Device" dataType="07" modification="true" accessUSDO="rw" accessPDO="t"/>
            <CANopenFDDataElement subIndex="06" name="Serial" dataType="09" modification="true" accessUSDO="ro" accessPDO="no"/>
            <CANopenFDDataElement subIndex="0A" name="Output size" dataType="05" modification="true" accessUSDO="rw" accessPDO="r" defaultValue="1"/>
            <CANopenFDDataElement subIndex="0B" name="Input size" dataType="05" modification="true" accessUSDO="ro" accessPDO="t" defaultValue="32"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6013" name="History" objectType="9" dataType="81">
            <CANopenFDDataElement subIndex="00" name="Highest" dataType="05" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="13"/>
            <CANopenFDDataElement subIndex="01" name="Capacity" dataType="05" modification="true" accessUSDO="ro" accessPDO="t" defaultValue="8"/>
            <CANopenFDDataElement subIndex="02" name="Newest" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="03" name="Acknowledged" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="04" name="Available" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="05" name="Control" dataType="06" modification="true" accessUSDO="rw" accessPDO="no"/>
            <CANopenFDDataElement subIndex="06" name="Log 1" dataType="1B" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="07" name="Log 2" dataType="1B" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="08" name="Log 3" dataType="1B" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="09" name="Log 4" dataType="1B" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="0A" name="Log 5" dataType="1B" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="0B" name="Log 6" dataType="1B" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="0C" name="Log 7" dataType="1B" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="0D" name="Log 8" dataType="1B" modification="true" accessUSDO="ro" accessPDO="t"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6014" name="Input block" objectType="7" dataType="60">
            <CANopenFDDataElement subIndex="00" name="Input" dataType="60" modification="true" accessUSDO="ro" accessPDO="t" accessSRDO="tx"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6015" name="Output block" objectType="7" dataType="60">
            <CANopenFDDataElement subIndex="00" name="Output" dataType="60" modification="true" accessUSDO="wo" accessPDO="r" accessSRDO="rx"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6100" name="Mailbox" objectType="8" dataType="83">
            <CANopenFDDataElement subIndex="00" name="Highest" dataType="05" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="4"/>
            <CANopenFDDataElement subIndex="01" name="Request" dataType="0A" modification="true" accessUSDO="wo" accessPDO="no"/>
            <CANopenFDDataElement subIndex="02" name="Pending" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="03" name="Error" dataType="06" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="04" name="Reply" dataType="0A" modification="true" accessUSDO="ro" accessPDO="no"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6110" name="Mailbox" objectType="8" dataType="83">
            <CANopenFDDataElement subIndex="00" name="Highest" dataType="05" modification="false" accessUSDO="ro" accessPDO="no" defaultValue="4"/>
            <CANopenFDDataElement subIndex="01" name="Request" dataType="0A" modification="true" accessUSDO="wo" accessPDO="no"/>
            <CANopenFDDataElement subIndex="02" name="Pending" dataType="05" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="03" name="Error" dataType="06" modification="true" accessUSDO="ro" accessPDO="t"/>
            <CANopenFDDataElement subIndex="04" name="Reply" dataType="0A" modification="true" accessUSDO="ro" accessPDO="no"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6400" name="Port settings" objectType="9" dataType="82">
            <CANopenFDDataElement subIndex="00" name="Highest" dataType="05" modification="false" accessUSDO="rw" accessPDO="no" defaultValue="9"/>
            <CANopenFDDataElement subIndex="01" name="Mode" dataType="05" modification="true" accessUSDO="rw" accessPDO="r" defaultValue="3" actualValue="0"/>
            <CANopenFDDataElement subIndex="02" name="Cycle" dataType="05" modification="true" accessUSDO="rw" accessPDO="r"/>
            <CANopenFDDataElement subIndex="03" name="Revision" dataType="05" modification="true" accessUSDO="rw" accessPDO="r"/>
            <CANopenFDDataElement subIndex="04" name="Vendor" dataType="06" modification="true" accessUSDO="rw" accessPDO="r"/>
            <CANopenFDDataElement subIndex="05" name="Device" dataType="07" modification="true" accessUSDO="rw" accessPDO="r"/>
            <CANopenFDDataElement subIndex="06" name="Serial" dataType="09" modification="true" accessUSDO="rw" accessPDO="no"/>
            <CANopenFDDataElement subIndex="07" name="Verify" dataType="05" modification="true" accessUSDO="rw" accessPDO="r" defaultValue="0"/>
            <CANopenFDDataElement subIndex="08" name="Storage" dataType="05" modification="true" accessUSDO="rw" accessPDO="r" defaultValue="0"/>
            <CANopenFDDataElement subIndex="09" name="Backup" dataType="0A" modification="true" accessUSDO="rw" accessPDO="no"/>
          </CANopenFDDataObject>
          <CANopenFDDataObject index="6410" name="Port settings" objectType="9" dataType="82">
            <CANopenFDDataElement subIndex="00" name="Highest" dataType="05" modification="false" accessUSDO="rw" accessPDO="no" defaultValue="9"/>
            <CANopenFDDataElement subIndex="01" name="Mode" dataType="05" modification="true" accessUSDO="rw" accessPDO="r" defaultValue="0" actualValue="3"/>
            <CANopenFDDataElement subIndex="02" name="Cycle" dataType="05" modification="true" accessUSDO="rw" accessPDO="r"/>
            <CANopenFDDataElement subIndex="03" name="Revision" dataType="05" modification="true" accessUSDO="rw" accessPDO="r"/>
            <CANopenFDDataElement subIndex="04" name="Vendor" dataType="06" modification="true" accessUSDO="rw" accessPDO="r"/>
            <CANopenFDDataElement subIndex="05" name="Device" dataType="07" modification="true" accessUSDO="rw" accessPDO="r"/>
            <CANopenFDDataElement subIndex="06" name="Serial" dataType="09" modification="true" accessUSDO="rw" accessPDO="no"/>
            <CANopenFDDataElement subIndex="07" name="Verify" dataType="05" modification="true" accessUSDO="rw" accessPDO="r" defaultValue="0"/>
            <CANopenFDDataElement subIndex="08" name="Storage" dataType="05" modification="true" accessUSDO="rw" accessPDO="r" defaultValue="0"/>
            <CANopenFDDataElement subIndex="09" name="Backup" dataType="0A" modification="true" accessUSDO="rw" accessPDO="no"/>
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
        <CANopenFDGeneralProperties granularity="8" nrOfRxPDO="1" nrOfTxPDO="1"/>
        <deviceCommissioning nodeID="7" nodeName="GatewayDual" actualBitrates="21"
                             networkID="1" networkName="Lab" master="false"/>
      </NetworkManagement>
    </ProfileBody>
  </ISO15745Profile>
</ISO15745ProfileContainer>
