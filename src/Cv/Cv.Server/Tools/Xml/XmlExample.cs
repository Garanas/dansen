namespace Cv.Server.Tools.Xml;

/// <summary>The travel form of the tool and its story, with the rules for it. With the line ends of a web page, also when
/// this file was checked out on Windows: the script compares the form with what is in the field.</summary>
public static class XmlExample
{
    public static readonly string Form =
        """
        <?xml version="1.0" encoding="UTF-8"?>
        <reis klasse="2">
        <van>Utrecht Centraal</van><naar>Groningen</naar>
        <datum>2026-12-21</datum><reizigers>2</reizigers>
        </reis>
        """.ReplaceLineEndings("\n");

    public static readonly string Rules =
        """
        <?xml version="1.0" encoding="UTF-8"?>
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema">
          <xs:element name="reis">
            <xs:complexType>
              <xs:sequence>
                <xs:element name="van" type="xs:string"/>
                <xs:element name="naar" type="xs:string"/>
                <xs:element name="datum" type="xs:date"/>
                <xs:element name="reizigers" type="xs:positiveInteger"/>
                <xs:element name="opmerking" type="xs:string" minOccurs="0"/>
              </xs:sequence>
              <xs:attribute name="klasse" use="required">
                <xs:simpleType>
                  <xs:restriction base="xs:string">
                    <xs:enumeration value="1"/>
                    <xs:enumeration value="2"/>
                  </xs:restriction>
                </xs:simpleType>
              </xs:attribute>
            </xs:complexType>
          </xs:element>
        </xs:schema>
        """.ReplaceLineEndings("\n");
}
