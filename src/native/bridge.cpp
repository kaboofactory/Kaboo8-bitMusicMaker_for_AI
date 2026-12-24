// SPDX-License-Identifier: LGPL-2.1-or-later
#include <algorithm>
#include <vector>
#include "Nes_Apu.h"
#include "Nes_Vrc6_Apu.h"
#include "ymfm_opn.h"

struct Chip : ymfm::ymfm_interface {
    std::vector<uint8_t> sample;
    virtual void write(int addr, int value)=0;
    virtual void render(float* out,int frames)=0;
    virtual ~Chip()=default;
};
struct Fc final : Chip {
    Blip_Buffer buf;
    Nes_Apu apu;
    Nes_Vrc6_Apu vrc;
    Fc() {
        if(buf.set_sample_rate(48000)) throw 1;
        buf.clock_rate(1789773);
        apu.set_output(&buf);
        vrc.set_output(&buf);
        apu.dmc_reader=[this](int addr) {
            unsigned i=addr&0x3fff;
            return i<sample.size()?int(sample[i]):0;
        };
    }
    void write(int a,int v) override {
        if(a>=0x9000) vrc.write_osc(0,(a>>12)-9,a&3,v);
        else apu.write_register(0,a,v);
    }
    void render(float* out,int n) override {
        blip_sample_t pcm[1024];
        int clocks=buf.count_clocks(n);
        apu.end_frame(clocks);
        vrc.end_frame(clocks);
        buf.end_frame(clocks);
        if(buf.read_samples(pcm,n)!=n) throw 2;
        for(int i=0;i<n;i++) out[2*i]=out[2*i+1]=pcm[i]/32768.f;
    }
};
struct Opna final : Chip {
    ymfm::ym2608 chip;
    int phase=0;
    Opna():chip(*this) {
        chip.set_fidelity(ymfm::OPN_FIDELITY_MIN);
        chip.reset();
        write(0x29,0x80);
        write(7,0x3f);
    }
    uint8_t ymfm_external_read(ymfm::access_class type,uint32_t addr) override {
        return type==ymfm::ACCESS_ADPCM_B && addr<sample.size()?sample[addr]:0;
    }
    void write(int a,int v) override {
        int port=(a>>8)*2;
        chip.write(port,a&255);
        chip.write(port+1,v);
    }
    void render(float* out,int frames) override {
        for(int i=0;i<frames;i++){
            phase+=7987200;
            int count=phase/(48*48000);
            phase%=48*48000;
            ymfm::ym2608::output_data block[4];
            chip.generate(block,count);
            for(int c=0;c<2;c++){
                float sum=0;
                for(int j=0;j<count;j++) sum+=block[j].data[c]+block[j].data[2];
                *out++=sum/(32768.f*count);
            }
        }
    }
};
#define API extern "C" __declspec(dllexport)
API int abi(){return 1;}
API Chip* create_chip(int type) try {
    if(type==0) return new Fc();
    if(type==1) return new Opna();
    return nullptr;
} catch(...){return nullptr;}
API void release_chip(Chip* p){delete p;}
API int load_sample(Chip* p,uint8_t* data,int n) try {
    if(!p||!data||n<=0||n>16777216) return -1;
    p->sample.assign(data,data+n);
    return 0;
} catch(...){return -1;}
API int write_chip(Chip* p,int a,int v) try {
    if(!p||v<0||v>255||a<0||a>65535) return -1;
    if(dynamic_cast<Fc*>(p)){
        if(!((a>=0x4000&&a<=0x4013)||a==0x4015||a==0x4017||
             (a>=0x9000&&a<=0xb002&&(a&4095)<=2))) return -1;
    } else if(a>511) return -1;
    p->write(a,v);
    return 0;
} catch(...){return -1;}
API int render_chip(Chip* p,float* out,int n) try {
    if(!p||!out||n<1||n>1024) return -1;
    p->render(out,n);
    return 0;
} catch(...){return -1;}
